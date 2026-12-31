using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class ApplyForShiftHandlerTests
{
    [Theory]
    [InlineData(false, "seeker")]
    [InlineData(true, null)]
    public async Task RejectsMissingIdentityBeforeTransaction(bool authenticated, string? id)
    {
        var store = new ApplyForShiftTestStore { IsAuthenticated = authenticated, UserId = id };
        await Reject(store, new(1), ErrorCode.AuthenticationRequired);
        Assert.Equal(0, store.Begins);
    }

    [Theory]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task RejectsNonActiveAccount(AccountStatus status)
    {
        var store = new ApplyForShiftTestStore();
        store.User!.AccountStatus = status;
        await Reject(store, new(1), ErrorCode.AccountBlockedOrInactive);
        Assert.Equal(0, store.Begins);
    }

    [Fact]
    public async Task RejectsMissingUserOrProfile()
    {
        await Reject(new() { User = null }, new(1), ErrorCode.AccountBlockedOrInactive);
        var store = new ApplyForShiftTestStore { Profile = null };
        await Reject(store, new(1), ErrorCode.JobSeekerNotFound);
        Assert.Equal(1, store.Rollbacks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatesPendingGraphAndPersistsOnlyStableReference(bool attachCv)
    {
        var store = new ApplyForShiftTestStore();
        store.Shift!.Job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 1 });
        var result = await store.Handler().HandleAsync(new(1, "  Cover note  ", attachCv, AiScreeningConsent: true));
        Assert.True(result.IsSuccess);
        var application = Assert.IsType<JobApplication>(store.Added);
        Assert.Equal("seeker", application.JobSeekerId);
        Assert.Equal(10, application.JobId);
        Assert.Equal(ApplicationStatus.Pending, application.Status);
        Assert.Equal("Cover note", application.CoverLetter);
        Assert.Equal(attachCv ? "stable-cv-reference" : null, application.CvSnapshotUrl);
        Assert.Equal(attachCv ? 1 : 0, store.StorageReads);
        Assert.Equal(store.Now, application.AppliedAtUtc);
        var history = Assert.Single(application.ApplicationStatusHistories);
        Assert.Equal("PENDING", history.NewStatus);
        Assert.Equal("seeker", history.ActorUserId);
        Assert.Equal(store.Now, history.CreatedAtUtc);
        Assert.Equal(AiScreeningTaskStatus.Pending, application.AiScreeningTask!.Status);
        Assert.Equal(store.Now, application.AiConsentAtUtc);
        Assert.Equal("2026-12", application.AiConsentVersion);
        Assert.Equal(0, application.AiScreeningTask.RetryCount);
        Assert.Equal(1, store.Saves);
        Assert.Equal(1, store.Commits);
        Assert.Equal(0, store.Rollbacks);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ApplicationIsAcceptedWithoutQueuingAiWhenNotConsentedOrNothingToScreen(bool hasCriteria, bool consent)
    {
        var store = new ApplyForShiftTestStore();
        if (hasCriteria) store.Shift!.Job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 1 });

        var result = await store.Handler().HandleAsync(new(1, "Cover note", AiScreeningConsent: consent));

        Assert.True(result.IsSuccess);
        Assert.Null(store.Added!.AiScreeningTask);
        Assert.Null(store.Added.AiConsentAtUtc);
        Assert.Null(store.Added.AiConsentVersion);
    }

    [Fact]
    public async Task NoCriteriaNeedsNoAiAndWhitespaceCoverBecomesNull()
    {
        var store = new ApplyForShiftTestStore();
        await store.Handler().HandleAsync(new(1, "  "));
        Assert.Null(store.Added!.AiScreeningTask);
        Assert.Null(store.Added.CoverLetter);
    }

    [Fact]
    public async Task DuplicateAndConfirmedConflictRejectWithoutAddingGraph()
    {
        var duplicate = new ApplyForShiftTestStore { AlreadyApplied = true };
        await Reject(duplicate, new(1), ErrorCode.ApplicationAlreadyExists);
        Assert.Equal(1, duplicate.Rollbacks);
        var conflict = new ApplyForShiftTestStore { HasConflict = true };
        await Reject(conflict, new(1), ErrorCode.ApplicationConfirmedShiftConflict);
        Assert.Equal(1, conflict.Rollbacks);
    }

    [Fact]
    public async Task SelectedCvMissingOrInvalidAbortsApplication()
    {
        var missing = new ApplyForShiftTestStore();
        missing.Profile!.JobSeekerCv = null;
        await Reject(missing, new(1, AttachCurrentCv: true), ErrorCode.CvNotFound);
        var invalid = new ApplyForShiftTestStore { StorageError = ErrorCode.CvStorageReferenceInvalid };
        await Reject(invalid, new(1, AttachCurrentCv: true), ErrorCode.CvStorageReferenceInvalid);
        Assert.Equal(1, invalid.Rollbacks);
    }

    [Fact]
    public async Task MissingShiftRejectsWithoutAddingGraph()
    {
        await Reject(new() { Shift = null }, new(1), ErrorCode.JobShiftNotFound);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task RejectsAtOrAfterShiftStartButAllowsImmediatelyBefore(int secondsAfterStart)
    {
        var store = new ApplyForShiftTestStore();
        store.Shift!.WorkDate = DateOnly.FromDateTime(store.Now.AddHours(7));
        store.Shift.StartTime = store.Now.AddHours(7).AddSeconds(-secondsAfterStart).TimeOfDay;
        store.Shift.EndTime = store.Shift.StartTime.Add(TimeSpan.FromHours(1));
        if (secondsAfterStart < 0)
            Assert.True((await store.Handler().HandleAsync(new(1))).IsSuccess);
        else
            await Reject(store, new(1), ErrorCode.ApplicationShiftUnavailable);
    }

    [Fact]
    public async Task SaveFailureRollsBackAndKeepsOriginalExceptionEvenWhenRollbackFails()
    {
        var failure = new InvalidOperationException("save failed");
        var store = new ApplyForShiftTestStore { CommitError = failure, RollbackFails = true };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.Handler().HandleAsync(new(1)));
        Assert.Same(failure, error);
        Assert.Equal(1, store.Rollbacks);
        Assert.Equal(0, store.Commits);
        Assert.False(store.RollbackToken.IsCancellationRequested);
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(8, 8)]
    [InlineData(12, 8)]
    [InlineData(23, 25)]
    public async Task RejectsInvalidShiftTimeRange(int start, int end)
    {
        var store = new ApplyForShiftTestStore();
        store.Shift!.StartTime = TimeSpan.FromHours(start);
        store.Shift.EndTime = TimeSpan.FromHours(end);
        await Reject(store, new(1), ErrorCode.ApplicationShiftUnavailable);
    }

    [Fact]
    public async Task CancellationUsesIndependentRollbackToken()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var store = new ApplyForShiftTestStore { CommitError = new OperationCanceledException(cancellation.Token) };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.Handler().HandleAsync(new(1), cancellation.Token));
        Assert.Equal(1, store.Rollbacks);
        Assert.NotEqual(cancellation.Token, store.RollbackToken);
        Assert.False(store.RollbackToken.IsCancellationRequested);
    }

    private static async Task Reject(ApplyForShiftTestStore store, ApplyForShiftCommand command, ErrorCode expected)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => store.Handler().HandleAsync(command));
        Assert.Same(expected, error.ErrorCode);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Commits);
    }
}

internal sealed class ApplyForShiftTestStore : IApplicationRepository, IShiftRepository, IUnitOfWork,
    ICurrentUser, IUserRepository, IJobSeekerCvRepository, IProtectedDocumentStorage, IClock
{
    public ApplyForShiftHandler Handler() => new(this, this, this, new(), this, this, this, this, this);
    public DateTime Now { get; } = new(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc);
    public DateTime UtcNow => Now;
    public string? UserId { get; set; } = "seeker";
    public string? Email => null;
    public string? Role => "JOBSEEKER";
    public bool IsAuthenticated { get; set; } = true;
    public User? User { get; set; } = new() { Id = "seeker", AccountStatus = AccountStatus.Active };
    public JobSeeker? Profile { get; set; } = new() { Id = "seeker", JobSeekerCv = new() { FileUrl = "stable-cv-reference" } };
    public JobTimeSlot? Shift { get; set; } = new()
    {
        Id = 1, JobId = 10, WorkDate = new DateOnly(2026, 11, 3), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12),
        Job = new Job { Id = 10, Status = JobStatus.Open, AiModerationStatus = JobAiModerationStatus.Approved }
    };
    public JobApplication? Added { get; private set; }
    public JobApplication? WithdrawalApplication { get; set; } = new()
    {
        Id = 42, JobSeekerId = "seeker", JobId = 10, JobTimeSlotId = 1, CvSnapshotUrl = "submitted-cv",
        Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" }
    };
    public List<ApplicationStatusHistory> Histories { get; } = [];
    public List<Notification> Notifications { get; } = [];
    public List<NotificationOutbox> Outbox { get; } = [];
    public bool AlreadyApplied { get; set; }
    public bool HasConflict { get; set; }
    public int Adds { get; private set; }
    public int Saves { get; private set; }
    public int Begins { get; private set; }
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }
    public int StorageReads { get; private set; }
    public ErrorCode? StorageError { get; set; }
    public Exception? CommitError { get; set; }
    public bool RollbackFails { get; set; }
    public CancellationToken RollbackToken { get; private set; }
    public Task BeginTransactionAsync(CancellationToken cancellationToken) { Begins++; return Task.CompletedTask; }
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) { Saves++; return Task.FromResult(1); }
    public async Task CommitTransactionAsync(CancellationToken cancellationToken)
    {
        if (CommitError is not null) throw CommitError;
        await SaveChangesAsync(cancellationToken); Commits++;
    }
    public Task RollbackTransactionAsync(CancellationToken cancellationToken)
    {
        Rollbacks++; RollbackToken = cancellationToken;
        if (RollbackFails) throw new InvalidOperationException("rollback failed");
        return Task.CompletedTask;
    }
    public Task<User?> GetByIdWithRoleAsync(string id, CancellationToken cancellationToken) => Task.FromResult(User);
    public Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken cancellationToken)
    {
        Assert.Equal(1, Begins);
        Assert.Equal(UserId, id);
        return Task.FromResult(Profile);
    }
    public Task<bool> HasAlreadyAppliedAsync(string id, long shift, CancellationToken cancellationToken) => Task.FromResult(AlreadyApplied);
    public Task<bool> HasConfirmedShiftConflictAsync(string id, DateOnly date, TimeSpan start, TimeSpan end, CancellationToken cancellationToken) => Task.FromResult(HasConflict);
    public Task AddAsync(JobApplication application, CancellationToken cancellationToken) { Adds++; Added = application; application.Id = 1; return Task.CompletedTask; }
    Task<JobTimeSlot?> IShiftRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => Task.FromResult(Shift);
    public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, bool download, CancellationToken cancellationToken)
    {
        StorageReads++;
        if (StorageError is not null) throw new AppException(StorageError);
        return Task.FromResult(new ProtectedDocumentAccess("ephemeral-access-url", Now.AddMinutes(5)));
    }
    public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public void Remove(JobSeekerCv cv) => throw new NotSupportedException();
    public Task<string> UploadPdfAsync(Stream content, string owner, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task DeleteUncommittedAsync(string reference, string owner, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> ExistsByUsernameAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<CampusJob.Domain.Entities.Role?> GetRoleByNameAsync(string role, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task AddUserAsync(User user, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task AddJobSeekerProfileAsync(JobSeeker seeker, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<JobApplication?> IApplicationRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task UpdateAsync(JobApplication application, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task<JobApplication?> GetMyApplicationForUpdateAsync(long id, string owner, CancellationToken cancellationToken)
    {
        Assert.Equal(1, Begins);
        return Task.FromResult(WithdrawalApplication is { } item && item.Id == id && item.JobSeekerId == owner ? item : null);
    }
    public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken) { Histories.Add(history); return Task.CompletedTask; }
    public Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken)
    { Notifications.Add(notification); Outbox.Add(outbox); return Task.CompletedTask; }
    public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long id, long? shift, ApplicationStatus? status, string? keyword, int page, int size, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<JobApplication?> GetCandidateApplicationDetailAsync(long job, long application, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<JobTimeSlot>> GetByJobIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<JobTimeSlot>> GetAvailableShiftsByDateAsync(DateOnly date, CancellationToken cancellationToken) => throw new NotSupportedException();
}
