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

            // Chỉ quét tài khoản công khai (JOBSEEKER/RECRUITER) chưa xác minh email và không còn hoạt động cập nhật quá RetentionHours.
            // Loại trừ MANAGER/ADMIN và dùng UpdatedAtUtc để không xóa nhầm tài khoản mới được Admin chỉnh sửa.
            var candidates = await dbContext.Users
                .Include(u => u.Role)
                .Where(u => u.AccountStatus == AccountStatus.PendingVerification
                         && u.EmailVerifiedAtUtc == null
                         && u.UpdatedAtUtc <= cutoffUtc
                         && u.Role != null
                         && (u.Role.Name == "JOBSEEKER" || u.Role.Name == "RECRUITER"))
                .OrderBy(u => u.UpdatedAtUtc)
                .Take(_options.BatchSize)
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0) return 0;

            var pruned = new List<User>(candidates.Count);
            foreach (var candidate in candidates)
            {
                try
                {
                    dbContext.Users.Remove(candidate);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    pruned.Add(candidate);
                }
                catch (DbUpdateException fkEx)
                {
                    // Cô lập lỗi khóa ngoại Restrict (vd: NotificationOutbox) để không làm hỏng cả lô dọn dẹp
                    dbContext.Entry(candidate).State = EntityState.Detached;
                    _logger.LogWarning(fkEx,
                        "UnverifiedAccountPrunerWorker: Bỏ qua tài khoản {UserId} ({Username}) do còn tham chiếu khóa ngoại.",
                        candidate.Id, candidate.Username);
                }
            }

            if (pruned.Count == 0) return 0;

            _logger.LogInformation(
                "UnverifiedAccountPrunerWorker: Đã xóa {Count} tài khoản chưa kích hoạt quá {Hours} giờ.",
                pruned.Count, _options.RetentionHours);

            // Ghi nhật ký hệ thống qua AuditLog.Create để chuẩn hóa payload & sanitize giới hạn kích thước
            var logEntry = AuditLog.Create(
                "UNVERIFIED_ACCOUNTS_PRUNED",
                $"Tự động xóa {pruned.Count} tài khoản rác chưa kích hoạt email sau {_options.RetentionHours} giờ.",
                new
                {
                    prunedCount = pruned.Count,
                    retentionHours = _options.RetentionHours,
                    accounts = pruned.Select(u => new { u.Id, u.Username, u.Email, u.CreatedAtUtc, u.UpdatedAtUtc })
                },
                SystemLogCategory.System,
                SystemLogLevel.Information,
                metadata: new AuditMetadata(Source: nameof(UnverifiedAccountPrunerWorker)));

            dbContext.SystemLogs.Add(logEntry);
            await dbContext.SaveChangesAsync(cancellationToken);

            return pruned.Count;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét dọn tài khoản chưa kích hoạt (Unverified Account Pruner).");
            return 0;
        }
    }
}
