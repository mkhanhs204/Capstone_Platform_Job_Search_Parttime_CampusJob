using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Features.Moderation.Commands.DecideJobModeration;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public sealed class DecideJobModerationHandlerTests
{
    [Fact]
    public async Task ChangesRequested_FromPending_DoesNotRefundQuotaOrWarnOrLock()
    {
        var store = new FakeStore(
            urgent: false,
            initialNormalQuota: 2,
            initialUrgentQuota: 1,
            initialWarnings: 2,
            initialModerationStatus: JobManagerModerationStatus.Pending);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "CHANGES_REQUESTED", "Vui lòng bổ sung địa chỉ cụ thể.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.NotNull(outcome.Data);
        Assert.Equal("ChangesRequested", outcome.Data.ManagerModerationStatus);
        Assert.False(outcome.Data.QuotaRefunded);
        Assert.False(outcome.Data.WarningIssued);
        Assert.Equal(2, outcome.Data.WarningCount);
        Assert.False(outcome.Data.AccountLocked);

        Assert.Equal(JobManagerModerationStatus.ChangesRequested, store.Job.ManagerModerationStatus);
        Assert.Equal(2, store.Quota.NormalPostsRemaining);
        Assert.Equal(1, store.Quota.UrgentPostsRemaining);
        Assert.DoesNotContain(store.Ledgers, l => l.Reason == RecruiterQuotaLedgerReason.JobRejectedRefund);
        Assert.Equal(2, store.User.WarningCount);
        Assert.Equal(AccountStatus.Active, store.User.AccountStatus);
        Assert.Equal(0, store.Sessions.IncrementCount);
        Assert.Equal(0, store.Sessions.RevokeCount);

        var jobAction = Assert.Single(store.ModerationActions);
        Assert.Equal(ModerationActionContentType.Job, jobAction.ContentType);
        Assert.Equal("ChangesRequested", jobAction.NewStatus);
        Assert.Equal("Vui lòng bổ sung địa chỉ cụ thể.", jobAction.Reason);

        var notif = Assert.Single(store.Notifications.JobModeratedCalls);
        Assert.Equal("CHANGES_REQUESTED", notif.Decision);
        Assert.False(notif.Details?.QuotaRefunded);
        Assert.Null(notif.Details?.WarningCount);
        Assert.Empty(store.Notifications.AccountStatusCalls);
    }

    [Fact]
    public async Task ChangesRequested_RequiresReasonNote()
    {
        var store = new FakeStore(initialModerationStatus: JobManagerModerationStatus.Pending);
        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "CHANGES_REQUESTED", "   ", "mgr-1"));

        Assert.False(outcome.IsSuccess);
        Assert.False(outcome.IsNotFound);
        Assert.NotNull(outcome.ValidationError);
        Assert.Equal(JobManagerModerationStatus.Pending, store.Job.ManagerModerationStatus);
        Assert.Equal(0, store.Commits);
    }

    [Theory]
    [InlineData(false, "NORMAL")]
    [InlineData(true, "URGENT")]
    public async Task DirectReject_FromPending_BelowThreshold_RefundsMatchingQuotaAndRecordsWarning(
        bool isUrgent, string expectedRefundType)
    {
        var store = new FakeStore(
            urgent: isUrgent,
            initialNormalQuota: 3,
            initialUrgentQuota: 1,
            initialWarnings: 1,
            initialModerationStatus: JobManagerModerationStatus.Pending,
            purchaseIdOnDeduction: 99);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Nội dung có dấu hiệu thu phí giữ chỗ.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.NotNull(outcome.Data);
        Assert.Equal("Rejected", outcome.Data.ManagerModerationStatus);
        Assert.True(outcome.Data.IsHidden);
        Assert.True(outcome.Data.QuotaRefunded);
        Assert.Equal(expectedRefundType, outcome.Data.RefundedQuotaType);
        Assert.True(outcome.Data.WarningIssued);
        Assert.Equal(2, outcome.Data.WarningCount);
        Assert.Equal(5, outcome.Data.MaxWarnings);
        Assert.False(outcome.Data.AccountLocked);

        Assert.Equal(isUrgent ? 3 : 4, store.Quota.NormalPostsRemaining);
        Assert.Equal(isUrgent ? 2 : 1, store.Quota.UrgentPostsRemaining);

        var refundLedger = Assert.Single(store.Ledgers, l => l.Reason == RecruiterQuotaLedgerReason.JobRejectedRefund);
        Assert.Equal(store.Job.Id, refundLedger.JobId);
        Assert.Equal(99, refundLedger.PurchaseId);
        Assert.Equal(1, refundLedger.QuantityChange);
        Assert.Equal(isUrgent ? RecruiterQuotaLedgerQuotaType.Urgent : RecruiterQuotaLedgerQuotaType.Normal, refundLedger.QuotaType);

        Assert.Equal(2, store.User.WarningCount);
        Assert.Equal(AccountStatus.Active, store.User.AccountStatus);
        Assert.Equal(0, store.Sessions.IncrementCount);
        Assert.Equal(0, store.Sessions.RevokeCount);

        var jobAction = Assert.Single(store.ModerationActions);
        Assert.Equal(ModerationActionContentType.Job, jobAction.ContentType);
        Assert.Equal(ModerationActionAction.Reject, jobAction.Action);
        Assert.Equal("Rejected", jobAction.NewStatus);

        var notif = Assert.Single(store.Notifications.JobModeratedCalls);
        Assert.Equal("REJECTED", notif.Decision);
        Assert.True(notif.Details?.QuotaRefunded);
        Assert.Equal(2, notif.Details?.WarningCount);
        Assert.False(notif.Details?.AccountLocked);
        Assert.Empty(store.Notifications.AccountStatusCalls);
    }

    [Fact]
    public async Task DirectReject_FromChangesRequested_AlsoRefundsQuotaAndWarns()
    {
        var store = new FakeStore(
            urgent: false,
            initialNormalQuota: 0,
            initialWarnings: 0,
            initialModerationStatus: JobManagerModerationStatus.ChangesRequested);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Vi phạm chính sách nghiêm trọng.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.True(outcome.Data!.QuotaRefunded);
        Assert.Equal(1, store.Quota.NormalPostsRemaining);
        Assert.Equal(1, store.User.WarningCount);
        Assert.Equal(AccountStatus.Active, store.User.AccountStatus);
    }

    [Fact]
    public async Task DirectReject_OnFifthWarning_RefundsQuotaAndAutoLocksAccountAndRevokesSessions()
    {
        var store = new FakeStore(
            urgent: false,
            initialNormalQuota: 1,
            initialWarnings: 4,
            initialModerationStatus: JobManagerModerationStatus.Pending);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Tái phạm đăng tin lừa đảo lần 5.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.NotNull(outcome.Data);
        Assert.True(outcome.Data.QuotaRefunded);
        Assert.True(outcome.Data.WarningIssued);
        Assert.Equal(5, outcome.Data.WarningCount);
        Assert.Equal(5, outcome.Data.MaxWarnings);
        Assert.True(outcome.Data.AccountLocked);

        Assert.Equal(2, store.Quota.NormalPostsRemaining);
        Assert.Equal(5, store.User.WarningCount);
        Assert.Equal(AccountStatus.Blocked, store.User.AccountStatus);

        Assert.Equal(1, store.Sessions.IncrementCount);
        Assert.Equal(1, store.Sessions.RevokeCount);
        Assert.True(store.Sessions.IncrementHappenedBeforeCommit);
        Assert.True(store.Sessions.RevokeHappenedAfterCommit);

        Assert.Equal(2, store.ModerationActions.Count);
        var userBlockAction = Assert.Single(store.ModerationActions, a => a.ContentType == ModerationActionContentType.User);
        Assert.Equal(store.User.Id, userBlockAction.TargetId);
        Assert.Equal(ModerationActionAction.ChangeAccountStatus, userBlockAction.Action);
        Assert.Equal("ACTIVE", userBlockAction.PreviousStatus);
        Assert.Equal("BLOCKED", userBlockAction.NewStatus);

        var jobNotif = Assert.Single(store.Notifications.JobModeratedCalls);
        Assert.True(jobNotif.Details?.AccountLocked);
        Assert.Equal(5, jobNotif.Details?.WarningCount);

        var accountNotif = Assert.Single(store.Notifications.AccountStatusCalls);
        Assert.Equal(store.User.Id, accountNotif.UserId);
        Assert.Equal(AccountStatus.Blocked, accountNotif.NewStatus);
        Assert.Contains("5/5", accountNotif.Reason);
    }

    [Fact]
    public async Task DirectReject_AlreadyRejectedJob_ReturnsBadRequestWithoutDoubleRefundOrDoubleWarning()
    {
        var store = new FakeStore(
            initialNormalQuota: 5,
            initialWarnings: 3,
            initialModerationStatus: JobManagerModerationStatus.Rejected);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Thử từ chối lại.", "mgr-1"));

        Assert.False(outcome.IsSuccess);
        Assert.Equal(5, store.Quota.NormalPostsRemaining);
        Assert.Equal(3, store.User.WarningCount);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task Approve_PreviouslyRejectedWithQuotaRefunded_ReturnsBadRequest()
    {
        var store = new FakeStore(
            initialNormalQuota: 5,
            initialWarnings: 1,
            initialModerationStatus: JobManagerModerationStatus.Rejected,
            alreadyRefunded: true);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "APPROVED", null, "mgr-1"));

        Assert.False(outcome.IsSuccess);
        Assert.NotNull(outcome.ValidationError);
        Assert.Equal(JobManagerModerationStatus.Rejected, store.Job.ManagerModerationStatus);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task Approve_FromPendingHiddenByAiRule_UnhidesAndApprovesJob()
    {
        var store = new FakeStore(
            initialModerationStatus: JobManagerModerationStatus.Pending,
            initialIsHidden: true);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "APPROVED", null, "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.Equal(JobManagerModerationStatus.Approved, store.Job.ManagerModerationStatus);
        Assert.False(store.Job.IsHidden);
        Assert.False(outcome.Data!.QuotaRefunded);
        Assert.False(outcome.Data.WarningIssued);
    }

    [Fact]
    public async Task Takedown_AlreadyApprovedLiveJob_DoesNotRefundQuotaOrWarn()
    {
        var store = new FakeStore(
            initialNormalQuota: 2,
            initialWarnings: 1,
            initialModerationStatus: JobManagerModerationStatus.Approved);

        var handler = store.CreateHandler();

        var outcome = await handler.HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Gỡ tin theo khiếu nại.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.Equal(JobManagerModerationStatus.Rejected, store.Job.ManagerModerationStatus);
        Assert.True(store.Job.IsHidden);
        Assert.False(outcome.Data!.QuotaRefunded);
        Assert.False(outcome.Data.WarningIssued);
        Assert.Equal(2, store.Quota.NormalPostsRemaining);
        Assert.Equal(1, store.User.WarningCount);
    }

    [Fact]
    public async Task DirectReject_AlreadyWarnedByAi_StillRefundsWithoutSecondWarning()
    {
        var store = new FakeStore(initialWarnings: 4) { HasAiWarning = true };
        var outcome = await store.CreateHandler().HandleAsync(
            new DecideJobModerationCommand(store.Job.Id, "REJECTED", "Nội dung vi phạm.", "mgr-1"));

        Assert.True(outcome.IsSuccess);
        Assert.True(outcome.Data!.QuotaRefunded);
        Assert.False(outcome.Data.WarningIssued);
        Assert.Equal(4, store.User.WarningCount);
        Assert.Equal(AccountStatus.Active, store.User.AccountStatus);
        Assert.Null(Assert.Single(store.Notifications.JobModeratedCalls).Details?.WarningCount);
    }

    private sealed class FakeStore : IJobModerationDecisionRepository, IUnitOfWork
    {
        public bool HasAiWarning { get; init; }
        public Task<bool> HasAiWarningAsync(long jobId, CancellationToken cancellationToken = default) =>
            Task.FromResult(HasAiWarning && jobId == Job.Id);

        public User User { get; }
        public Recruiter Recruiter { get; }
        public Job Job { get; }
        public RecruiterQuota Quota { get; private set; }
        public List<RecruiterQuotaLedger> Ledgers { get; } = [];
        public List<ModerationAction> ModerationActions { get; } = [];
        public FakeSessions Sessions { get; }
        public FakeNotifications Notifications { get; } = new();
        public int Commits { get; private set; }

        public FakeStore(
            bool urgent = false,
            int initialNormalQuota = 2,
            int initialUrgentQuota = 1,
            int initialWarnings = 0,
            JobManagerModerationStatus initialModerationStatus = JobManagerModerationStatus.Pending,
            bool initialIsHidden = false,
            long? purchaseIdOnDeduction = null,
            bool alreadyRefunded = false)
        {
            Sessions = new FakeSessions(() => Commits > 0);
            User = new User
            {
                Id = "usr-rec-1",
                Username = "recruiter1",
                Email = "rec@example.com",
                FullName = "Nhà tuyển dụng Test",
                WarningCount = initialWarnings,
                AccountStatus = AccountStatus.Active
            };
            Recruiter = new Recruiter
            {
                Id = User.Id,
                CompanyName = "Công ty ABC",
                IsVerified = true,
                User = User
            };
            Quota = new RecruiterQuota
            {
                RecruiterId = Recruiter.Id,
                NormalPostsRemaining = initialNormalQuota,
                UrgentPostsRemaining = initialUrgentQuota
            };
            Job = new Job
            {
                Id = 101,
                RecruiterId = Recruiter.Id,
                Recruiter = Recruiter,
                Title = "Nhân viên phục vụ bán thời gian",
                Status = JobStatus.Open,
                Urgent = urgent,
                IsHidden = initialIsHidden,
                AiModerationStatus = JobAiModerationStatus.Flagged,
                ManagerModerationStatus = initialModerationStatus,
                CreatedAtUtc = new DateTime(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc),
                Version = Guid.NewGuid()
            };

            Ledgers.Add(new RecruiterQuotaLedger
            {
                Id = 1,
                RecruiterId = Recruiter.Id,
                PurchaseId = purchaseIdOnDeduction,
                JobId = Job.Id,
                QuotaType = urgent ? RecruiterQuotaLedgerQuotaType.Urgent : RecruiterQuotaLedgerQuotaType.Normal,
                QuantityChange = -1,
                Reason = RecruiterQuotaLedgerReason.JobPosted,
                CreatedAtUtc = Job.CreatedAtUtc
            });

            if (alreadyRefunded)
            {
                Ledgers.Add(new RecruiterQuotaLedger
                {
                    Id = 2,
                    RecruiterId = Recruiter.Id,
                    PurchaseId = purchaseIdOnDeduction,
                    JobId = Job.Id,
                    QuotaType = urgent ? RecruiterQuotaLedgerQuotaType.Urgent : RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = 1,
                    Reason = RecruiterQuotaLedgerReason.JobRejectedRefund,
                    CreatedAtUtc = Job.CreatedAtUtc.AddMinutes(5)
                });
            }
        }

        public DecideJobModerationHandler CreateHandler() =>
            new(this, this, Sessions, Notifications, new FixedClock());

        public Task<Job?> GetJobWithRecruiterAndUserAsync(long jobId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Job.Id == jobId ? Job : null);

        public Task<bool> HasQuotaRefundForJobAsync(long jobId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Ledgers.Any(l =>
                l.JobId == jobId
                && l.Reason == RecruiterQuotaLedgerReason.JobRejectedRefund
                && l.QuantityChange > 0));

        public Task<RecruiterQuotaLedger?> GetLatestJobPostingDeductionAsync(long jobId, string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Ledgers
                .Where(l => l.JobId == jobId
                    && l.RecruiterId == recruiterId
                    && l.Reason == RecruiterQuotaLedgerReason.JobPosted
                    && l.QuantityChange < 0)
                .OrderByDescending(l => l.CreatedAtUtc)
                .FirstOrDefault());

        public Task<RecruiterQuota?> GetQuotaForUpdateAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Quota.RecruiterId == recruiterId ? Quota : null);

        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quota = quota;
            return Task.CompletedTask;
        }

        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
        {
            Ledgers.Add(ledger);
            return Task.CompletedTask;
        }

        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default)
        {
            ModerationActions.Add(action);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            Commits++;
            return Task.CompletedTask;
        }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FakeSessions : IAuthSessionService
    {
        private readonly Func<bool> _hasCommitted;
        public int IncrementCount { get; private set; }
        public int RevokeCount { get; private set; }
        public bool IncrementHappenedBeforeCommit { get; private set; }
        public bool RevokeHappenedAfterCommit { get; private set; }

        public FakeSessions(Func<bool> hasCommitted) => _hasCommitted = hasCommitted;

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(1L);
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        {
            IncrementCount++;
            if (!_hasCommitted()) IncrementHappenedBeforeCommit = true;
            return Task.FromResult((long)IncrementCount + 1);
        }
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) => Task.FromResult<AuthSessionData?>(null);
        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            RevokeCount++;
            if (_hasCommitted()) RevokeHappenedAfterCommit = true;
            return Task.CompletedTask;
        }
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default) => Task.FromResult("123456");
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeNotifications : IModerationNotificationService
    {
        public List<(string RecruiterId, long JobId, string Decision, string? Note, JobModerationNotificationDetails? Details)> JobModeratedCalls { get; } = [];
        public List<(string UserId, AccountStatus NewStatus, string Reason)> AccountStatusCalls { get; } = [];

        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default)
        {
            JobModeratedCalls.Add((recruiterId, jobId, decision, note, null));
            return Task.CompletedTask;
        }

        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, JobModerationNotificationDetails? details, string? managerId = null, CancellationToken cancellationToken = default)
        {
            JobModeratedCalls.Add((recruiterId, jobId, decision, note, details));
            return Task.CompletedTask;
        }

        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyUserAccountStatusChangedAsync(string userId, string? recipientEmail, string? recipientName, AccountStatus newStatus, string reason, CancellationToken cancellationToken = default)
        {
            AccountStatusCalls.Add((userId, newStatus, reason));
            return Task.CompletedTask;
        }
    }
}
