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
/// Worker phát hiện hành vi bất thường và spam ngầm qua Redis (NS-17).
/// Tự động tạm khóa tài khoản vi phạm, hủy bỏ phiên đăng nhập và tạo phiếu Báo cáo vi phạm cho Quản trị viên xét duyệt.
/// </summary>
public class AnomalySpamDetectionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AnomalySpamDetectionWorker> _logger;
    private readonly IAnomalySpamTracker _spamTracker;
    private readonly AnomalySpamDetectionOptions _options;

    public AnomalySpamDetectionWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<AnomalySpamDetectionWorker> logger,
        IAnomalySpamTracker spamTracker,
        IOptions<AnomalySpamDetectionOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _spamTracker = spamTracker;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanInterval = TimeSpan.FromSeconds(_options.ScanIntervalSeconds > 0 ? _options.ScanIntervalSeconds : 30);

        _logger.LogInformation(
            "AnomalySpamDetectionWorker đã khởi động. Chu kỳ quét: {IntervalSeconds}s. Cửa sổ giám sát: {WindowSeconds}s.",
            scanInterval.TotalSeconds, _options.WindowSeconds);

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
            _logger.LogInformation("AnomalySpamDetectionWorker đã dừng.");
        }
    }

    /// <summary>
    /// Điểm thực thi một lượt phân tích và xử lý hành vi spam độc lập; có thể gọi trực tiếp trong kiểm thử hoặc lịch trình.
    /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled) return 0;

        cancellationToken.ThrowIfCancellationRequested();

        var monitoredUsers = await _spamTracker.GetMonitoredUsersAsync(cancellationToken);
        if (monitoredUsers.Count == 0) return 0;

        var suspendedCount = 0;

        foreach (var userId in monitoredUsers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var appCount = await _spamTracker.GetActivityCountAsync(userId, "APPLICATION_SUBMIT", cancellationToken);
                var postCount = await _spamTracker.GetActivityCountAsync(userId, "COMMUNITY_POST", cancellationToken);
                var commentCount = await _spamTracker.GetActivityCountAsync(userId, "COMMUNITY_COMMENT", cancellationToken);
                var reqCount = await _spamTracker.GetActivityCountAsync(userId, "GENERAL_REQUEST", cancellationToken);

                var reasons = new List<string>();

                if (appCount >= _options.ApplicationSpamThreshold)
                    reasons.Add($"Spam nộp đơn ứng tuyển ({appCount} đơn/{_options.WindowSeconds}s, ngưỡng: {_options.ApplicationSpamThreshold})");

                if (postCount >= _options.PostSpamThreshold)
                    reasons.Add($"Spam đăng bài cộng đồng ({postCount} bài/{_options.WindowSeconds}s, ngưỡng: {_options.PostSpamThreshold})");

                if (commentCount >= _options.CommentSpamThreshold)
                    reasons.Add($"Spam bình luận dồn dập ({commentCount} bình luận/{_options.WindowSeconds}s, ngưỡng: {_options.CommentSpamThreshold})");

                if (reqCount >= _options.GeneralRequestSpamThreshold)
                    reasons.Add($"Spam yêu cầu API quá tải ({reqCount} requests/{_options.WindowSeconds}s, ngưỡng: {_options.GeneralRequestSpamThreshold})");

                if (reasons.Count > 0)
                {
                    var violationSummary = string.Join("; ", reasons);

                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
                    var authSessionService = scope.ServiceProvider.GetRequiredService<IAuthSessionService>();

                    var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
                    if (user != null && user.AccountStatus != AccountStatus.Suspended && user.AccountStatus != AccountStatus.Blocked)
                    {
                        // 1. Tạm khóa tài khoản
                        user.AccountStatus = AccountStatus.Suspended;
                        user.UpdatedAtUtc = DateTime.UtcNow;

                        // 2. Thu hồi toàn bộ session đăng nhập trên Redis
                        await authSessionService.RevokeAllUserSessionsAsync(userId, cancellationToken);

                        // 3. Tìm tài khoản Quản trị viên để gán làm người báo cáo hệ thống
                        var reporterId = await dbContext.Users
                            .Where(u => u.Role.Name == "ADMIN" || u.Role.Name == "MANAGER")
                            .OrderBy(u => u.Id)
                            .Select(u => u.Id)
                            .FirstOrDefaultAsync(cancellationToken) ?? userId;

                        // 4. Tạo bản ghi Báo cáo vi phạm cho Manager duyệt
                        var report = new Report
                        {
                            ReporterId = reporterId,
                            TargetType = ReportTargetType.User,
                            TargetId = userId,
                            Reason = $"[Hệ thống tự động phát hiện]: Tài khoản có hành vi spam bất thường: {violationSummary}. Tài khoản đã tự động bị tạm khóa (Suspended) để Quản trị viên kiểm duyệt.",
                            Status = ReportStatus.Pending,
                            CreatedAtUtc = DateTime.UtcNow
                        };
                        dbContext.Reports.Add(report);

                        // 5. Ghi nhật ký bảo mật hệ thống
                        var log = new SystemLog
                        {
                            ActorUserId = userId,
                            EventType = "ANOMALY_SPAM_DETECTED",
                            Category = SystemLogCategory.Security,
                            Level = SystemLogLevel.Warning,
                            Message = $"Tài khoản {userId} ({user.Username}) bị tạm khóa do vi phạm ngưỡng spam: {violationSummary}.",
                            Source = nameof(AnomalySpamDetectionWorker),
                            CreatedAtUtc = DateTime.UtcNow
                        };
                        dbContext.SystemLogs.Add(log);

                        await dbContext.SaveChangesAsync(cancellationToken);

                        _logger.LogWarning(
                            "AnomalySpamDetectionWorker: Đã tạm khóa tài khoản {UserId} do phát hiện spam: {ViolationSummary}.",
                            userId, violationSummary);

                        suspendedCount++;
                    }

                    // Dọn dẹp dữ liệu kiểm toán của user đã xử lý
                    await _spamTracker.ClearUserActivityAsync(userId, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xử lý kiểm tra spam đối với user {UserId}.", userId);
            }
        }

        return suspendedCount;
    }
}
