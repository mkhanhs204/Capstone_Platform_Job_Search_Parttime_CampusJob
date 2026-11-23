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
using CampusJob.Application.Abstractions.ExternalServices;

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
        IOptions<NotificationOutboxOptions> options, ISystemAudit? audit = null, IClock? clock = null)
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
        if (!_options.Enabled || (!_options.EnableRealtimeDelivery && !_options.EnableEmailDelivery) || Interlocked.CompareExchange(ref _running, 1, 0) != 0) return 0;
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
                            .HandleAsync(new(id, _options.LeaseSeconds, _options.MaxAttempts + 1), cancellationToken)).Value;
                    if (claim is null) { skipped++; continue; }
                    var outcome = await DeliverAsync(claim, cancellationToken);
                    using var completionTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    completionTimeout.CancelAfter(TimeSpan.FromSeconds(_options.CompletionTimeoutSeconds));
                    await using var completion = _scopeFactory.CreateAsyncScope();
                    var accepted = (await completion.ServiceProvider.GetRequiredService<CompleteNotificationOutboxHandler>()
                        .HandleAsync(new(id, claim.ClaimToken, outcome, _options.MaxAttempts + 1), completionTimeout.Token)).Value;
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
        var outcome = NotificationDispatchOutcome.Delivered;
        async Task DeliverChannelAsync(NotificationDeliveryChannel channel, Func<IServiceProvider, CancellationToken, Task> send)
        {
            using var deliveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deliveryTimeout.CancelAfter(TimeSpan.FromSeconds(_options.DeliveryTimeoutSeconds));
            try
            {
                await using (var scope = _scopeFactory.CreateAsyncScope())
                    await send(scope.ServiceProvider, deliveryTimeout.Token).WaitAsync(deliveryTimeout.Token);
                using var checkpointTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                checkpointTimeout.CancelAfter(TimeSpan.FromSeconds(_options.CompletionTimeoutSeconds));
                await using var checkpoint = _scopeFactory.CreateAsyncScope();
                if (!await checkpoint.ServiceProvider.GetRequiredService<RecordNotificationChannelDeliveryHandler>()
                    .HandleAsync(new(claim.OutboxId, claim.ClaimToken, channel), checkpointTimeout.Token))
                    outcome = NotificationDispatchOutcome.TransientFailure;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (OperationCanceledException) { outcome = NotificationDispatchOutcome.TimedOut; }
            catch { outcome = channel == NotificationDeliveryChannel.Email ? NotificationDispatchOutcome.EmailTransientFailure : NotificationDispatchOutcome.TransientFailure; }
        }
        if (_options.EnableRealtimeDelivery && !claim.RealtimeDelivered)
            await DeliverChannelAsync(NotificationDeliveryChannel.Realtime, (services, token) => services.GetRequiredService<IRealtimeNotifier>()
                .SendNotificationToUserAsync(claim.RecipientUserId, claim.Notification, token));
        if (_options.EnableEmailDelivery && !claim.EmailDelivered && !string.IsNullOrWhiteSpace(claim.RecipientEmail))
            await DeliverChannelAsync(NotificationDeliveryChannel.Email, (services, token) => services.GetRequiredService<IEmailSender>()
                .SendEmailAsync(claim.RecipientEmail, "[CampusJob] " + claim.Notification.Title,
                    NotificationOutboxMessageFormatter.BuildHtmlEmail(claim.RecipientName ?? "bạn", claim.Notification.Title,
                        claim.Notification.Message, claim.EventType ?? claim.Notification.NotificationType), token));
        return outcome;
    }
}
