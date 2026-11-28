using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Caching;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public class NewBackgroundJobsIntegrationTests
{
    private static (CampusJobDbContext db, IServiceScopeFactory scopeFactory, FakeAuthSession authSession) CreateHarness()
    {
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var db = new CampusJobDbContext(options);

        var services = new ServiceCollection();
        services.AddScoped(_ => new CampusJobDbContext(options));
        var fakeAuth = new FakeAuthSession();
        services.AddSingleton<IAuthSessionService>(fakeAuth);
        services.AddSingleton<ICacheService, RedisCacheService>(); // RedisCacheService uses in-memory concurrent dictionary fallback
        services.AddSingleton<IAnomalySpamTracker, RedisAnomalySpamTracker>();
        services.AddLogging();

        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        return (db, scopeFactory, fakeAuth);
    }

    [Fact]
    public async Task UnverifiedAccountPrunerWorker_DeletesOnlyAccountsPendingVerificationOlderThan24h()
    {
        var (db, scopeFactory, _) = CreateHarness();
        var now = DateTime.UtcNow;

        var role = new Role { Id = 1, Name = "JOBSEEKER" };
        db.Roles.Add(role);

        // 1. Tài khoản rác: Pending quá 24h (không còn hoạt động cập nhật) -> Cần bị xóa
        var spammer = new User
        {
            Id = "user-spam-old",
            Username = "spam_old",
            Email = "spam_old@example.com",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            CreatedAtUtc = now.AddHours(-25),
            UpdatedAtUtc = now.AddHours(-25),
            RoleId = 1
        };

        // 2. Tài khoản mới: Pending mới 2h -> Giữ lại
        var newPending = new User
        {
            Id = "user-pending-new",
            Username = "pending_new",
            Email = "pending_new@example.com",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            CreatedAtUtc = now.AddHours(-2),
            UpdatedAtUtc = now.AddHours(-2),
            RoleId = 1
        };

        // 2b. Tài khoản tạo > 48h nhưng vừa được cập nhật 1h trước -> Giữ lại (theo UpdatedAtUtc)
        var recentlyUpdatedPending = new User
        {
            Id = "user-pending-updated",
            Username = "pending_updated",
            Email = "pending_updated@example.com",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            CreatedAtUtc = now.AddHours(-48),
            UpdatedAtUtc = now.AddHours(-1),
            RoleId = 1
        };

        // 3. Tài khoản đã active: Tạo 3 ngày trước -> Giữ lại
        var activeUser = new User
        {
            Id = "user-active",
            Username = "active_user",
            Email = "active@example.com",
            AccountStatus = AccountStatus.Active,
            EmailVerifiedAtUtc = now.AddDays(-3),
            CreatedAtUtc = now.AddDays(-3),
            UpdatedAtUtc = now.AddDays(-3),
            RoleId = 1
        };

        db.Users.AddRange(spammer, newPending, recentlyUpdatedPending, activeUser);
        await db.SaveChangesAsync();

        var prunerOptions = Options.Create(new UnverifiedAccountPrunerOptions
        {
            Enabled = true,
            RetentionHours = 24,
            BatchSize = 100
        });

        var pruner = new UnverifiedAccountPrunerWorker(
            scopeFactory,
            NullLogger<UnverifiedAccountPrunerWorker>.Instance,
            prunerOptions);

        // Thực thi worker
        var prunedCount = await pruner.RunOnceAsync();

        // Kiểm tra kết quả
        Assert.Equal(1, prunedCount);

        var remainingUsers = await db.Users.Select(u => u.Id).ToListAsync();
        Assert.DoesNotContain("user-spam-old", remainingUsers);
        Assert.Contains("user-pending-new", remainingUsers);
        Assert.Contains("user-pending-updated", remainingUsers);
        Assert.Contains("user-active", remainingUsers);

        // Kiểm tra SystemLog đã ghi nhận
        var log = await db.SystemLogs.FirstOrDefaultAsync(l => l.EventType == "UNVERIFIED_ACCOUNTS_PRUNED");
        Assert.NotNull(log);
        Assert.Equal(SystemLogCategory.System, log.Category);
        Assert.Contains("1", log.Message);
    }

    [Fact]
    public async Task ExpiredTokenSweeperWorker_PurgesExpiredOutboxAndOldGeneralLogs()
    {
        var (db, scopeFactory, _) = CreateHarness();
        var now = DateTime.UtcNow;

        var role = new Role { Id = 1, Name = "JOBSEEKER" };
        var user = new User
        {
            Id = "user-1",
            Username = "user1",
            Email = "user1@example.com",
            AccountStatus = AccountStatus.Active,
            RoleId = 1
        };
        db.Roles.Add(role);
        db.Users.Add(user);

        // 1. Outbox đã gửi (SENT) quá 14 ngày -> Cần xóa
        var oldSentOutbox = new NotificationOutbox
        {
            Id = 1,
            RecipientUserId = "user-1",
            EventKey = "KEY-1",
            EventType = "PUSH",
            Payload = "{}",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Sent,
            DeliveredAtUtc = now.AddDays(-15),
            CreatedAtUtc = now.AddDays(-15)
        };
        db.Notifications.Add(new Notification
        {
            UserId = "user-1", SourceEventKey = "KEY-1", SourceEventType = "PUSH",
            NotificationType = "SYSTEM", Title = "Delivered", Content = "Retained deduplication receipt"
        });

        // 2. Outbox đã gửi mới 2 ngày -> Giữ lại
        var recentSentOutbox = new NotificationOutbox
        {
            Id = 2,
            RecipientUserId = "user-1",
            EventKey = "KEY-2",
            EventType = "PUSH",
            Payload = "{}",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Sent,
            DeliveredAtUtc = now.AddDays(-2),
            CreatedAtUtc = now.AddDays(-2)
        };

        // 3. Outbox đang chờ gửi (PENDING) -> Giữ lại
        var pendingOutbox = new NotificationOutbox
        {
            Id = 3,
            RecipientUserId = "user-1",
            EventKey = "KEY-3",
            EventType = "PUSH",
            Payload = "{}",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
            CreatedAtUtc = now.AddDays(-20)
        };

        // 4. Log thông thường quá 90 ngày -> Cần xóa
        var oldSystemLog = new SystemLog
        {
            Id = 1,
            EventType = "OLD_EVENT",
            Category = SystemLogCategory.System,
            Message = "Old system message",
            CreatedAtUtc = now.AddDays(-95)
        };

        // 5. Log bảo mật (SECURITY) quá 90 ngày -> Bảo lưu theo chính sách
        var securityLog = new SystemLog
        {
            Id = 2,
            EventType = "SECURITY_EVENT",
            Category = SystemLogCategory.Security,
            Message = "Security audit preserved",
            CreatedAtUtc = now.AddDays(-95)
        };

        var oldLegacySentOutbox = new NotificationOutbox
        {
            Id = 4, RecipientUserId = "user-1", EventKey = "LEGACY-SENT", EventType = "PUSH", Payload = "{}",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Sent, DeliveredAtUtc = now.AddDays(-30), CreatedAtUtc = now.AddDays(-30)
        };
        db.NotificationOutboxes.AddRange(oldSentOutbox, recentSentOutbox, pendingOutbox, oldLegacySentOutbox);
        db.SystemLogs.AddRange(oldSystemLog, securityLog);
        await db.SaveChangesAsync();

        var sweeperOptions = Options.Create(new ExpiredTokenSweeperOptions
        {
            Enabled = true,
            OutboxRetentionDays = 14,
            LogRetentionDays = 90,
            BatchSize = 100
        });

        var sweeper = new ExpiredTokenSweeperWorker(
            scopeFactory,
            NullLogger<ExpiredTokenSweeperWorker>.Instance,
            sweeperOptions);

        // Thực thi worker
        var purgedCount = await sweeper.RunOnceAsync();

        // 1 outbox + 1 log = 2
        Assert.Equal(2, purgedCount);

        var remainingOutboxIds = await db.NotificationOutboxes.Select(o => o.Id).ToListAsync();
        Assert.DoesNotContain(1L, remainingOutboxIds);
        Assert.Contains(2L, remainingOutboxIds);
        Assert.Contains(3L, remainingOutboxIds);
        Assert.Contains(4L, remainingOutboxIds); // Keep the only deduplication receipt for unlinked legacy events.

        var remainingLogIds = await db.SystemLogs.Select(l => l.Id).ToListAsync();
        Assert.DoesNotContain(1L, remainingLogIds);
        Assert.Contains(2L, remainingLogIds);
    }

    [Fact]
    public async Task AnomalySpamDetectionWorker_SuspendsUserRevokesSessionsAndGeneratesReport()
    {
        var (db, scopeFactory, fakeAuth) = CreateHarness();

        var adminRole = new Role { Id = 1, Name = "ADMIN" };
        var seekerRole = new Role { Id = 2, Name = "JOBSEEKER" };
        db.Roles.AddRange(adminRole, seekerRole);

        var admin = new User
        {
            Id = "admin-sys",
            Username = "admin",
            Email = "admin@campusjob.vn",
            AccountStatus = AccountStatus.Active,
            RoleId = 1
        };

        var spammer = new User
        {
            Id = "spammer-user",
            Username = "spammer",
            Email = "spammer@campusjob.vn",
            AccountStatus = AccountStatus.Active,
            RoleId = 2
        };

        db.Users.AddRange(admin, spammer);
        await db.SaveChangesAsync();

        var cacheService = new RedisCacheService();
        var tracker = new RedisAnomalySpamTracker(cacheService, NullLogger<RedisAnomalySpamTracker>.Instance);

        // Giả lập spam nộp đơn: 11 lần (vượt ngưỡng 10)
        for (int i = 0; i < 11; i++)
        {
            await tracker.RecordActivityAsync("spammer-user", "APPLICATION_SUBMIT", TimeSpan.FromSeconds(60));
        }

        var options = Options.Create(new AnomalySpamDetectionOptions
        {
            Enabled = true,
            WindowSeconds = 60,
            ApplicationSpamThreshold = 10,
            ScanIntervalSeconds = 30
        });

        var worker = new AnomalySpamDetectionWorker(
            scopeFactory,
            NullLogger<AnomalySpamDetectionWorker>.Instance,
            tracker,
            options);

        // Thực thi worker
        var suspendedCount = await worker.RunOnceAsync();

        // 1 user bị xử lý vi phạm
        Assert.Equal(1, suspendedCount);

        // 1. Kiểm tra trạng thái tài khoản chuyển thành SUSPENDED
        var updatedSpammer = await db.Users.AsNoTracking().FirstAsync(u => u.Id == "spammer-user");
        Assert.Equal(AccountStatus.Suspended, updatedSpammer.AccountStatus);

        // 2. Kiểm tra phiên làm việc bị thu hồi
        Assert.Contains("spammer-user", fakeAuth.RevokedUsers);

        // 3. Kiểm tra phiếu Báo cáo vi phạm (Report) đã được tạo tự động
        var report = await db.Reports.FirstOrDefaultAsync(r => r.TargetId == "spammer-user");
        Assert.NotNull(report);
        Assert.Equal(ReportTargetType.User, report.TargetType);
        Assert.Equal("admin-sys", report.ReporterId);
        Assert.Equal(ReportStatus.Pending, report.Status);
        Assert.Contains("Spam nộp đơn ứng tuyển", report.Reason);

        // 4. Kiểm tra SystemLog an ninh
        var securityLog = await db.SystemLogs.FirstOrDefaultAsync(l => l.EventType == "ANOMALY_SPAM_DETECTED");
        Assert.NotNull(securityLog);
        Assert.Equal(SystemLogCategory.Security, securityLog.Category);
        Assert.Equal(SystemLogLevel.Warning, securityLog.Level);
        Assert.Equal("spammer-user", securityLog.ActorUserId);

        // 5. Kiểm tra dữ liệu theo dõi của user đã được dọn sạch
        var remainingMonitored = await tracker.GetMonitoredUsersAsync();
        Assert.DoesNotContain("spammer-user", remainingMonitored);
    }

    public class FakeAuthSession : IAuthSessionService
    {
        public List<string> RevokedUsers { get; } = new();

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(1L);
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(2L);
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) => Task.FromResult<AuthSessionData?>(null);
        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            RevokedUsers.Add(userId);
            return Task.CompletedTask;
        }
        public Task<int> PurgeExpiredUserSessionsAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default) => Task.FromResult("123456");
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
