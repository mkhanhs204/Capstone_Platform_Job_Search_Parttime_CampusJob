using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Logging;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Worker chạy nền định kỳ mỗi 30 giây quét bảng notification_outbox (JOB-03)
/// để đẩy thông báo tức thời qua SignalR WebSocket (NS-05) và gửi Email (NS-03).
/// Hỗ trợ cơ chế chống gửi trùng theo EventKey và Exponential Backoff Retry (1p, 5p, 15p).
/// </summary>
public class NotificationOutboxWorker : BackgroundService
{
    public static readonly TimeSpan DefaultScanInterval = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly ILogger<NotificationOutboxWorker> _logger;
    private readonly NotificationOutboxOptions _options;
    private readonly ISystemAudit? _audit;
    private readonly IClock? _clock;

    public NotificationOutboxWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationOutboxWorker> logger,
        IOptions<NotificationOutboxOptions>? options = null,
        ISystemAudit? audit = null,
        IClock? clock = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options?.Value ?? new NotificationOutboxOptions();
        _audit = audit;
        _clock = clock;
    }

    public NotificationOutboxWorker(
        ILogger<NotificationOutboxWorker> logger,
        ISystemAudit? audit = null)
    {
        _logger = logger;
        _options = new NotificationOutboxOptions();
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var pollInterval = _options.PollIntervalSeconds > 0
            ? TimeSpan.FromSeconds(_options.PollIntervalSeconds)
            : DefaultScanInterval;

        _logger.LogInformation(
            "NotificationOutboxWorker started. ProcessingImplemented: {ProcessingImplemented}; poll interval: {IntervalSeconds}s; batch size: {BatchSize}; max retries: {MaxAttempts}.",
            true,
            pollInterval.TotalSeconds,
            _options.BatchSize,
            _options.MaxAttempts);

        if (_audit is not null)
        {
            await _audit.WriteAsync(
                AuditLog.Create(
                    "WORKER_STARTED",
                    "Worker xử lý hộp thư đi thông báo (Outbox) đã khởi động.",
                    new
                    {
                        job = nameof(NotificationOutboxWorker),
                        processingImplemented = true,
                        pollIntervalSeconds = (int)pollInterval.TotalSeconds,
                        batchSize = _options.BatchSize
                    },
                    metadata: new(Source: nameof(NotificationOutboxWorker))),
                stoppingToken);
        }

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(pollInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown
        }
        finally
        {
            _logger.LogInformation("NotificationOutboxWorker stopped.");
        }
    }

    /// <summary>
    /// Thực thi một lượt quét và gửi thông báo từ hàng đợi Outbox.
    /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || _scopeFactory is null)
        {
            return 0;
        }

        var processed = await AuditJob.RunAsync(
            _audit,
            nameof(NotificationOutboxWorker),
            async () => await DispatchOutboxBatchAsync(cancellationToken),
            cancellationToken,
            recordEmptyRuns: false);

        return processed ?? 0;
    }

    private async Task<int?> DispatchOutboxBatchAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var nowUtc = _clock?.UtcNow ?? DateTime.UtcNow;
        var batchSize = _options.BatchSize is >= 1 and <= 500 ? _options.BatchSize : 50;
        var maxRetries = _options.MaxAttempts > 0 ? _options.MaxAttempts : 3;
        var stuckCutoffUtc = nowUtc.AddMinutes(-(_options.StuckProcessingTimeoutMinutes > 0 ? _options.StuckProcessingTimeoutMinutes : 5));

        List<NotificationOutbox> candidates;
        await using var scope = _scopeFactory!.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var realtimeNotifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();
        var emailSender = scope.ServiceProvider.GetService<IEmailSender>();

        try
        {
            candidates = await dbContext.NotificationOutboxes
                .Include(o => o.RecipientUser)
                .Include(o => o.Application)
                    .ThenInclude(a => a!.Job)
                .Where(o =>
                    o.DeliveryStatus == NotificationOutboxDeliveryStatus.Pending ||
                    (o.DeliveryStatus == NotificationOutboxDeliveryStatus.Failed &&
                     o.AttemptCount <= maxRetries &&
                     o.NextAttemptAtUtc != null &&
                     o.NextAttemptAtUtc <= nowUtc) ||
                    (o.DeliveryStatus == NotificationOutboxDeliveryStatus.Processing &&
                     o.AttemptCount <= maxRetries &&
                     o.CreatedAtUtc <= stuckCutoffUtc))
                .OrderBy(o => o.CreatedAtUtc)
                .ThenBy(o => o.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "NotificationOutboxWorker failed to query pending outbox records.");
            return 0;
        }

        if (candidates.Count == 0)
        {
            return 0;
        }

        // 1. Claim bản ghi sang trạng thái PROCESSING để tránh các luồng khác xử lý trùng
        foreach (var item in candidates)
        {
            item.DeliveryStatus = NotificationOutboxDeliveryStatus.Processing;
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        // Tải thông báo in-app gần nhất của những người nhận trong lô để lấy chính xác Title/Content (nếu có)
        var recipientIds = candidates
            .Select(c => c.RecipientUserId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        var recentNotifications = await dbContext.Notifications
            .AsNoTracking()
            .Where(n => recipientIds.Contains(n.UserId))
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(batchSize * 2)
            .ToListAsync(cancellationToken);

        var sentCount = 0;
        var failedCount = 0;

        // 2. Xử lý gửi từng bản ghi qua SignalR WebSocket & Email
        foreach (var outbox in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dispatchTimeUtc = _clock?.UtcNow ?? DateTime.UtcNow;

            try
            {
                var matchedInApp = MatchInAppNotification(outbox, recentNotifications);
                var formatted = NotificationOutboxMessageFormatter.Format(outbox, matchedInApp);

                // Kênh 1: Đẩy thông báo tức thời qua SignalR WebSocket (NS-05)
                if (_options.EnableRealtimeDelivery &&
                    realtimeNotifier is not null &&
                    !string.IsNullOrWhiteSpace(outbox.RecipientUserId))
                {
                    await realtimeNotifier.SendNotificationToUserAsync(
                        outbox.RecipientUserId,
                        formatted.Title,
                        formatted.Message,
                        formatted.RealtimePayload,
                        cancellationToken);
                }

                // Kênh 2: Gửi thông báo qua Email (NS-03) nếu người nhận có địa chỉ Email hợp lệ
                if (_options.EnableEmailDelivery &&
                    emailSender is not null &&
                    ShouldSendEmailToRecipient(outbox.RecipientUser))
                {
                    await emailSender.SendEmailAsync(
                        outbox.RecipientUser!.Email.Trim(),
                        formatted.EmailSubject,
                        formatted.EmailHtmlBody,
                        cancellationToken);
                }

                MarkAsSent(outbox, dispatchTimeUtc);
                sentCount++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failedCount++;
                ApplyRetryOrFailure(outbox, ex, dispatchTimeUtc, maxRetries);

                _logger.LogWarning(
                    ex,
                    "NotificationOutboxWorker failed to dispatch outbox #{OutboxId} (EventKey={EventKey}, Attempt={AttemptCount}/{MaxRetries}, NextAttemptAtUtc={NextAttemptAtUtc}).",
                    outbox.Id,
                    outbox.EventKey,
                    outbox.AttemptCount,
                    maxRetries,
                    outbox.NextAttemptAtUtc);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "NotificationOutboxWorker pass completed: scanned {ScannedCount}, sent {SentCount}, failed {FailedCount}.",
            candidates.Count,
            sentCount,
            failedCount);

        return sentCount;
    }

    public static void MarkAsSent(NotificationOutbox outbox, DateTime deliveredAtUtc)
    {
        outbox.DeliveryStatus = NotificationOutboxDeliveryStatus.Sent;
        outbox.DeliveredAtUtc = deliveredAtUtc;
        outbox.NextAttemptAtUtc = null;
        outbox.LastError = null;
    }

    public static void ApplyRetryOrFailure(
        NotificationOutbox outbox,
        Exception exception,
        DateTime nowUtc,
        int maxRetries = 3)
    {
        outbox.AttemptCount++;
        outbox.DeliveryStatus = NotificationOutboxDeliveryStatus.Failed;
        outbox.LastError = SanitizeErrorMessage(exception);

        if (outbox.AttemptCount <= maxRetries)
        {
            outbox.NextAttemptAtUtc = nowUtc.Add(GetRetryDelay(outbox.AttemptCount));
        }
        else
        {
            outbox.NextAttemptAtUtc = null;
        }
    }

    /// <summary>
    /// Chính sách Exponential Backoff theo đặc tả JOB-03: 1 phút, 5 phút, 15 phút.
    /// </summary>
    public static TimeSpan GetRetryDelay(int attemptCount) => attemptCount switch
    {
        1 => TimeSpan.FromMinutes(1),
        2 => TimeSpan.FromMinutes(5),
        _ => TimeSpan.FromMinutes(15)
    };

    private static bool ShouldSendEmailToRecipient(User? recipient)
    {
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
        {
            return false;
        }

        return recipient.AccountStatus == AccountStatus.Active;
    }

    private static Notification? MatchInAppNotification(
        NotificationOutbox outbox,
        IReadOnlyList<Notification> recentNotifications)
    {
        return recentNotifications.FirstOrDefault(n =>
            string.Equals(n.UserId, outbox.RecipientUserId, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs((n.CreatedAtUtc - outbox.CreatedAtUtc).TotalSeconds) <= 5);
    }

    private static string SanitizeErrorMessage(Exception exception)
    {
        var raw = string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : $"{exception.GetType().Name}: {exception.Message}";

        return raw.Length <= 1000 ? raw : raw[..1000];
    }
}
