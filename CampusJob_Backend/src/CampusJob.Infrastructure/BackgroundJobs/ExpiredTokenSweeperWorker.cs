using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Worker quét dọn định kỳ Token, Session mồ côi và Outbox/Logs cũ đã hết hạn (NS-09).
/// Giúp bảo vệ an ninh thông tin, tối ưu bộ nhớ Redis và giảm tải cơ sở dữ liệu.
/// </summary>
public class ExpiredTokenSweeperWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredTokenSweeperWorker> _logger;
    private readonly ExpiredTokenSweeperOptions _options;

    public ExpiredTokenSweeperWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<ExpiredTokenSweeperWorker> logger,
        IOptions<ExpiredTokenSweeperOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanInterval = TimeSpan.FromMinutes(_options.ScanIntervalMinutes > 0 ? _options.ScanIntervalMinutes : 30);

        _logger.LogInformation(
            "ExpiredTokenSweeperWorker đã khởi động. Chu kỳ quét: {IntervalMinutes} phút, Lưu outbox: {OutboxDays} ngày, Lưu logs: {LogDays} ngày.",
            scanInterval.TotalMinutes, _options.OutboxRetentionDays, _options.LogRetentionDays);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(scanInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            _logger.LogInformation("ExpiredTokenSweeperWorker đã dừng.");
        }
    }

    /// <summary>
    /// Điểm thực thi một lượt quét dọn độc lập; có thể gọi trực tiếp trong kiểm thử hoặc lịch trình.
    /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled) return 0;

        cancellationToken.ThrowIfCancellationRequested();

        var totalPurged = 0;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var authSessionService = scope.ServiceProvider.GetRequiredService<IAuthSessionService>();

            // 1. Quét dọn NotificationOutbox đã gửi thành công (SENT) và quá hạn lưu trữ
            var outboxCutoff = DateTime.UtcNow.AddDays(-_options.OutboxRetentionDays);
            var expiredOutbox = await dbContext.NotificationOutboxes
                .Where(o => o.DeliveryStatus == NotificationOutboxDeliveryStatus.Sent
                         && (o.DeliveredAtUtc != null ? o.DeliveredAtUtc <= outboxCutoff : o.CreatedAtUtc <= outboxCutoff)
                         // Retain the event key if no durable inbox receipt exists (including legacy rows).
                         && dbContext.Notifications.Any(n => n.SourceEventKey == o.EventKey
                             && n.UserId == o.RecipientUserId && n.SourceEventType == o.EventType
                             && n.SourceApplicationId == o.ApplicationId))
                .OrderBy(o => o.CreatedAtUtc)
                .Take(_options.BatchSize)
                .ToListAsync(cancellationToken);

            if (expiredOutbox.Count > 0)
            {
                dbContext.NotificationOutboxes.RemoveRange(expiredOutbox);
                totalPurged += expiredOutbox.Count;
            }

            // 2. Quét dọn SystemLogs thông thường cũ quá hạn lưu trữ (bảo lưu logs an ninh SECURITY)
            var logCutoff = DateTime.UtcNow.AddDays(-_options.LogRetentionDays);
            var expiredLogs = await dbContext.SystemLogs
                .Where(l => l.Category != SystemLogCategory.Security
                         && l.CreatedAtUtc <= logCutoff)
                .OrderBy(l => l.CreatedAtUtc)
                .Take(_options.BatchSize)
                .ToListAsync(cancellationToken);

            if (expiredLogs.Count > 0)
            {
                dbContext.SystemLogs.RemoveRange(expiredLogs);
                totalPurged += expiredLogs.Count;
            }

            if (totalPurged > 0)
            {
                await dbContext.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "ExpiredTokenSweeperWorker: Đã dọn dẹp {OutboxCount} thông báo outbox và {LogCount} logs cũ hết hạn.",
                    expiredOutbox.Count, expiredLogs.Count);
            }

            return totalPurged;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét dọn token/logs hết hạn (Expired Token Sweeper).");
            return totalPurged;
        }
    }
}
