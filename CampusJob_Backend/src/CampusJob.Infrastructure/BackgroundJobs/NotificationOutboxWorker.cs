using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Application.Features.Notifications.DTOs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class NotificationOutboxWorker : BackgroundService
{
    private readonly ILogger<NotificationOutboxWorker> _logger;
    private readonly ISystemAudit? _audit;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly NotificationOutboxOptions _options;
    private long _afterId;
    private int _running;

    public NotificationOutboxWorker(IServiceScopeFactory scopeFactory, ILogger<NotificationOutboxWorker> logger,
        IOptions<NotificationOutboxOptions> options, ISystemAudit? audit = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _audit = audit;
        _options = options.Value;
        if (!_options.IsValid())
            throw new OptionsValidationException(NotificationOutboxOptions.SectionName, typeof(NotificationOutboxOptions),
                ["Invalid outbox timing/batch configuration. Lease must exceed delivery and completion timeouts by at least five seconds."]);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationOutboxWorker started. ProcessingImplemented: true; enabled: {Enabled}; interval: {IntervalSeconds}s; batch: {BatchSize}.",
            _options.Enabled, _options.IntervalSeconds, _options.BatchSize);
        try
        {
            if (_audit is not null)
            {
                try { await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Notification outbox processing started.",
                    new { job = nameof(NotificationOutboxWorker), processingImplemented = true, enabled = _options.Enabled },
                    metadata: new(Source: nameof(NotificationOutboxWorker))), stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch { _logger.LogWarning("Outbox worker startup audit could not be recorded."); }
            }
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(_options.IntervalSeconds), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { _logger.LogInformation("NotificationOutboxWorker stopped."); }
    }

    // Internal maintenance entry point. No HTTP route can force delivery or overwrite a lease.
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_options.Enabled || Interlocked.CompareExchange(ref _running, 1, 0) != 0) return 0;
        try
        {
            IReadOnlyList<long> candidates;
            try
            {
                await using var scan = _scopeFactory.CreateAsyncScope();
                candidates = (await scan.ServiceProvider.GetRequiredService<GetNotificationDispatchCandidatesHandler>()
                    .HandleAsync(new(_options.BatchSize, _afterId), cancellationToken)).Value;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch
            {
                _logger.LogError("Outbox scan failed; the next scheduled pass will retry.");
                return 0;
            }
            var sent = 0;
            var skipped = 0;
            var failed = 0;
            foreach (var id in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    NotificationOutboxClaimDto? claim;
                    // Claim immediately before sending, instead of leasing a whole waiting batch.
                    await using (var scope = _scopeFactory.CreateAsyncScope())
                        claim = (await scope.ServiceProvider.GetRequiredService<ClaimNotificationOutboxHandler>()
                            .HandleAsync(new(id, _options.LeaseSeconds), cancellationToken)).Value;
                    if (claim is null) { skipped++; continue; }
                    var outcome = await DeliverAsync(claim, cancellationToken);
                    using var completionTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    completionTimeout.CancelAfter(TimeSpan.FromSeconds(_options.CompletionTimeoutSeconds));
                    await using var completion = _scopeFactory.CreateAsyncScope();
                    var accepted = (await completion.ServiceProvider.GetRequiredService<CompleteNotificationOutboxHandler>()
                        .HandleAsync(new(id, claim.ClaimToken, outcome), completionTimeout.Token)).Value;
                    if (accepted && outcome == NotificationDispatchOutcome.Delivered) sent++;
                    else if (accepted) failed++;
                    else skipped++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch
                {
                    failed++;
                    _logger.LogWarning("Outbox {OutboxId} could not finish; any retained lease will recover after expiry.", id);
                }
                finally { _afterId = id; }
            }
            if (candidates.Count < _options.BatchSize) _afterId = 0;
            _logger.LogInformation("Outbox pass: scanned {Scanned}, sent {Sent}, skipped/recovered {Skipped}, failed/deferred {Failed}.",
                candidates.Count, sent, skipped, failed);
            return sent;
        }
        finally { Volatile.Write(ref _running, 0); }
    }

    private async Task<NotificationDispatchOutcome> DeliverAsync(NotificationOutboxClaimDto claim, CancellationToken cancellationToken)
    {
        using var deliveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deliveryTimeout.CancelAfter(TimeSpan.FromSeconds(_options.DeliveryTimeoutSeconds));
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            // Only the supported realtime channel is enabled here. Email/FCM integrate separately.
            // WaitAsync bounds even a provider that does not observe cancellation promptly.
            await scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>()
                .SendNotificationToUserAsync(claim.RecipientUserId, claim.Notification, deliveryTimeout.Token)
                .WaitAsync(deliveryTimeout.Token);
            return NotificationDispatchOutcome.Delivered;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return NotificationDispatchOutcome.TimedOut; }
        catch { return NotificationDispatchOutcome.TransientFailure; }
    }
}
