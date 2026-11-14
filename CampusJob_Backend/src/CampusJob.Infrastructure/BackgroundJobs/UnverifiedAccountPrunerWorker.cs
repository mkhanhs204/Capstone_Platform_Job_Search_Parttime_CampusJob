using CampusJob.Application.Common.Logging;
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
/// Worker quét dọn định kỳ các tài khoản người dùng đăng ký nhưng chưa xác minh email sau 24h (NS-14).
/// Tự động xóa tài khoản và dữ liệu liên quan (Cascade Delete) để giải phóng email và tối ưu cơ sở dữ liệu.
/// </summary>
public class UnverifiedAccountPrunerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UnverifiedAccountPrunerWorker> _logger;
    private readonly UnverifiedAccountPrunerOptions _options;

    public UnverifiedAccountPrunerWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<UnverifiedAccountPrunerWorker> logger,
        IOptions<UnverifiedAccountPrunerOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanInterval = TimeSpan.FromMinutes(_options.ScanIntervalMinutes > 0 ? _options.ScanIntervalMinutes : 60);

        _logger.LogInformation(
            "UnverifiedAccountPrunerWorker đã khởi động. Chu kỳ quét: {IntervalMinutes} phút, Thời gian giữ tài khoản rác: {RetentionHours} giờ, Kích thước lô: {BatchSize}.",
            scanInterval.TotalMinutes, _options.RetentionHours, _options.BatchSize);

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
            _logger.LogInformation("UnverifiedAccountPrunerWorker đã dừng.");
        }
    }

    /// <summary>
    /// Điểm thực thi một lượt quét dọn độc lập; có thể gọi trực tiếp trong kiểm thử hoặc lịch trình.
    /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled) return 0;

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();

            var cutoffUtc = DateTime.UtcNow.AddHours(-_options.RetentionHours);

            var candidates = await dbContext.Users
                .Where(u => u.AccountStatus == AccountStatus.PendingVerification
                         && u.EmailVerifiedAtUtc == null
                         && u.CreatedAtUtc <= cutoffUtc)
                .OrderBy(u => u.CreatedAtUtc)
                .Take(_options.BatchSize)
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0) return 0;

            dbContext.Users.RemoveRange(candidates);
            await dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "UnverifiedAccountPrunerWorker: Đã xóa {Count} tài khoản chưa kích hoạt quá {Hours} giờ.",
                candidates.Count, _options.RetentionHours);

            // Ghi nhật ký hệ thống qua AuditLog.Create để chuẩn hóa payload & sanitize giới hạn kích thước
            var logEntry = AuditLog.Create(
                "UNVERIFIED_ACCOUNTS_PRUNED",
                $"Tự động xóa {candidates.Count} tài khoản rác chưa kích hoạt email sau {_options.RetentionHours} giờ.",
                new
                {
                    prunedCount = candidates.Count,
                    retentionHours = _options.RetentionHours,
                    accounts = candidates.Select(u => new { u.Id, u.Username, u.Email, u.CreatedAtUtc })
                },
                SystemLogCategory.System,
                SystemLogLevel.Information,
                metadata: new AuditMetadata(Source: nameof(UnverifiedAccountPrunerWorker)));

            dbContext.SystemLogs.Add(logEntry);
            await dbContext.SaveChangesAsync(cancellationToken);

            return candidates.Count;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét dọn tài khoản chưa kích hoạt (Unverified Account Pruner).");
            return 0;
        }
    }
}
