using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Application.Features.Notifications.DTOs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using CampusJob.Application.Abstractions.ExternalServices;
using System.Text.Json;
using CampusJob.Infrastructure.Integrations.Firebase;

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
        if (!_options.Enabled || (!_options.EnableRealtimeDelivery && !_options.EnableEmailDelivery && !_options.EnablePushDelivery) || Interlocked.CompareExchange(ref _running, 1, 0) != 0) return 0;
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
        async Task DeliverChannelAsync(NotificationDeliveryChannel channel, Func<IServiceProvider, CancellationToken, Task>? send = null)
        {
            using var deliveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deliveryTimeout.CancelAfter(TimeSpan.FromSeconds(_options.DeliveryTimeoutSeconds));
            try
            {
                IReadOnlyList<long>? partial = null;
                await using (var scope = _scopeFactory.CreateAsyncScope())
                {
                    if (channel == NotificationDeliveryChannel.Push)
                    {
                        var push = await SendPushToUserDevicesAsync(scope.ServiceProvider, claim, deliveryTimeout.Token)
                            .WaitAsync(deliveryTimeout.Token);
                        if (push.Failure is { } failure) outcome = failure;
                        if (!push.Checkpoint) return;
                        partial = push.Partial;
                    }
                    else
                        await send!(scope.ServiceProvider, deliveryTimeout.Token).WaitAsync(deliveryTimeout.Token);
                }
                using var checkpointTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                checkpointTimeout.CancelAfter(TimeSpan.FromSeconds(_options.CompletionTimeoutSeconds));
                await using var checkpoint = _scopeFactory.CreateAsyncScope();
                if (!await checkpoint.ServiceProvider.GetRequiredService<RecordNotificationChannelDeliveryHandler>()
                    .HandleAsync(new(claim.OutboxId, claim.ClaimToken, channel, partial), checkpointTimeout.Token))
                    outcome = NotificationDispatchOutcome.TransientFailure;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (OperationCanceledException) { outcome = NotificationDispatchOutcome.TimedOut; }
            catch
            {
                outcome = channel == NotificationDeliveryChannel.Email
                    ? NotificationDispatchOutcome.EmailTransientFailure
                    : channel == NotificationDeliveryChannel.Push
                        ? NotificationDispatchOutcome.PushTransientFailure
                        : NotificationDispatchOutcome.TransientFailure;
            }
        }
        if (_options.EnableRealtimeDelivery && !claim.RealtimeDelivered)
            await DeliverChannelAsync(NotificationDeliveryChannel.Realtime, (services, token) => services.GetRequiredService<IRealtimeNotifier>()
                .SendNotificationToUserAsync(claim.RecipientUserId, claim.Notification, token));

        var isHighMatchJobAlert = string.Equals(claim.EventType, HighMatchAlertConstants.EventType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(claim.Notification.NotificationType, HighMatchAlertConstants.NotificationType, StringComparison.OrdinalIgnoreCase);

        if (_options.EnableEmailDelivery && !claim.EmailDelivered && !isHighMatchJobAlert && !string.IsNullOrWhiteSpace(claim.RecipientEmail))
            await DeliverChannelAsync(NotificationDeliveryChannel.Email, (services, token) => services.GetRequiredService<IEmailSender>()
                .SendEmailAsync(claim.RecipientEmail, "[CampusJob] " + claim.Notification.Title,
                    NotificationOutboxMessageFormatter.BuildHtmlEmail(claim.RecipientName ?? "bạn", claim.Notification.Title,
                        claim.Notification.Message, claim.EventType ?? claim.Notification.NotificationType), token));

        if (_options.EnablePushDelivery && !claim.PushDelivered)
            await DeliverChannelAsync(NotificationDeliveryChannel.Push);

        return outcome;
    }

    private sealed record PushProgress(bool Checkpoint, NotificationDispatchOutcome? Failure = null,
        IReadOnlyList<long>? Partial = null);

    private static async Task<PushProgress> SendPushToUserDevicesAsync(IServiceProvider services, NotificationOutboxClaimDto claim, CancellationToken token)
    {
        if (services.GetService<IOptions<FirebaseOptions>>()?.Value.Enabled == false) return new(false);
        var tokenRepo = services.GetRequiredService<IUserDeviceTokenRepository>();
        var accepted = claim.AcceptedDeviceIds?.ToHashSet() ?? [];
        var devices = (await tokenRepo.GetActiveByUserIdAsync(claim.RecipientUserId, token))
            .Where(d => !accepted.Contains(d.Id) && !string.IsNullOrWhiteSpace(d.DeviceToken)).ToArray();
        if (devices.Length == 0) return new(accepted.Count > 0);

        var result = await services.GetRequiredService<IPushSender>().SendMulticastAsync(
            devices.Select(d => d.DeviceToken).ToList(), claim.Notification.Title,
            claim.Notification.Message, BuildPushData(claim.Notification, claim.RecipientUserId), token);
        token.ThrowIfCancellationRequested();
        if (result.SkippedNotConfigured)
            return new(false, NotificationDispatchOutcome.PushNotConfigured);

        if (result.InvalidTokens.Count > 0)
        {
            await tokenRepo.DeactivateTokensAsync(result.InvalidTokens, token);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(token);
        }

        if (result.SuccessCount + result.FailureCount != devices.Length || result.FailureCount > result.InvalidTokens.Count)
        {
            var successes = result.AcceptedTokens.ToHashSet(StringComparer.Ordinal);
            accepted.UnionWith(devices.Where(d => successes.Contains(d.DeviceToken)).Select(d => d.Id));
            // Save only device row IDs under the current lease. Leave the channel open for retry.
            return new(successes.Count > 0, NotificationDispatchOutcome.PushTransientFailure, accepted.ToArray());
        }

        // No valid device is a skip. Only an FCM acknowledgement earns a push timestamp.
        return new(result.SuccessCount > 0 || accepted.Count > 0);
    }

    private static Dictionary<string, string> BuildPushData(RealtimeNotificationEvent notification, string recipientUserId)
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["recipientUserId"] = recipientUserId,
            ["notificationId"] = notification.Id.ToString(),
            ["eventId"] = notification.EventId,
            ["notificationType"] = notification.NotificationType
        };

        if (notification.Payload is JsonElement payloadElement && payloadElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in payloadElement.EnumerateObject())
            {
                if (data.ContainsKey(prop.Name)) continue;
                if (prop.Value.ValueKind == JsonValueKind.String)
                    data[prop.Name] = prop.Value.GetString() ?? string.Empty;
                else if (prop.Value.ValueKind == JsonValueKind.Number || prop.Value.ValueKind == JsonValueKind.True || prop.Value.ValueKind == JsonValueKind.False)
                    data[prop.Name] = prop.Value.ToString();
                else if (prop.Value.ValueKind == JsonValueKind.Array)
                    data[prop.Name] = string.Join(",", prop.Value.EnumerateArray().Select(e => e.ToString()));
            }
        }

        return data;
    }
}
