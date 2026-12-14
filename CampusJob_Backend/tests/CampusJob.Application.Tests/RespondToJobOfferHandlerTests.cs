using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public sealed class RespondToJobOfferHandlerTests
{
    private static readonly DateTime NowUtc = new(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Draft)]
    public async Task ConfirmAsync_WhenJobIsClosedOrDraft_ThrowsJobNoLongerAcceptingOffers(JobStatus jobStatus)
    {
        var store = new Store(CreateOfferedApplication(jobStatus, isHidden: false));
        var impact = OfferImpactCalculator.Calculate(store.OfferedApp, [store.OfferedApp], NowUtc);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            store.CreateHandler().ConfirmAsync(store.OfferedApp.Id, impact.ImpactVersion));

        Assert.Equal(ErrorCode.JobNoLongerAcceptingOffers, ex.ErrorCode);
        Assert.Equal(ApplicationStatus.Offered, store.OfferedApp.Status);
        Assert.Equal(0, store.Commits);
        Assert.True(store.Rollbacks > 0);
    }

    [Fact]
    public async Task ConfirmAsync_WhenJobIsOpenAndHidden_Succeeds()
    {
        var store = new Store(CreateOfferedApplication(JobStatus.Open, isHidden: true));
        var impact = OfferImpactCalculator.Calculate(store.OfferedApp, [store.OfferedApp], NowUtc);

        var result = await store.CreateHandler().ConfirmAsync(store.OfferedApp.Id, impact.ImpactVersion);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Confirmed, store.OfferedApp.Status);
        Assert.Equal(1, store.Commits);
        var notif = Assert.Single(store.Notifications);
        Assert.Equal("recruiter-1", notif.UserId);
        Assert.DoesNotContain(store.Notifications, n => n.UserId == store.OfferedApp.JobSeekerId);
    }

    [Fact]
    public async Task ConfirmAsync_WhenJobIsRejectedByManager_ThrowsJobNoLongerAcceptingOffers()
    {
        var offered = CreateOfferedApplication(JobStatus.Open, isHidden: true);
        offered.Job.ManagerModerationStatus = JobManagerModerationStatus.Rejected;
        var store = new Store(offered);
        var impact = OfferImpactCalculator.Calculate(store.OfferedApp, [store.OfferedApp], NowUtc);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            store.CreateHandler().ConfirmAsync(store.OfferedApp.Id, impact.ImpactVersion));

        Assert.Equal(ErrorCode.JobNoLongerAcceptingOffers, ex.ErrorCode);
        Assert.Equal(ApplicationStatus.Offered, store.OfferedApp.Status);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task ConfirmAsync_WhenJobIsRejectedByAi_ThrowsJobNoLongerAcceptingOffers()
    {
        var offered = CreateOfferedApplication(JobStatus.Open, isHidden: true);
        offered.Job.AiModerationStatus = JobAiModerationStatus.Rejected;
        var store = new Store(offered);
        var impact = OfferImpactCalculator.Calculate(store.OfferedApp, [store.OfferedApp], NowUtc);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            store.CreateHandler().ConfirmAsync(store.OfferedApp.Id, impact.ImpactVersion));

        Assert.Equal(ErrorCode.JobNoLongerAcceptingOffers, ex.ErrorCode);
        Assert.Equal(0, store.Commits);
    }

    [Theory]
    [InlineData(JobStatus.Open, JobType.SpecificShift)]
    [InlineData(JobStatus.Expired, JobType.SpecificShift)]
    [InlineData(JobStatus.Open, JobType.RecurringParttime)]
    [InlineData(JobStatus.Expired, JobType.RecurringParttime)]
    public async Task ConfirmAsync_WhenShiftJobHasExpiredByRecruitmentDeadline_StillSucceeds(JobStatus jobStatus, JobType type)
    {
        var offered = CreateOfferedApplication(jobStatus, isHidden: false);
        if (type == JobType.RecurringParttime)
        {
            offered.Job.JobType = type;
            offered.JobTimeSlotId = null;
            offered.JobTimeSlot = null;
            offered.JobRecurringShiftId = 3;
            offered.JobRecurringShift = new JobRecurringShift
            {
                Id = 3, JobId = offered.JobId, DaysOfWeek = "[1]",
                StartDate = new(2026, 11, 16), EndDate = new(2026, 12, 14),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 2
            };
        }
        offered.Job.ExpiredAtUtc = NowUtc.AddMinutes(-1);
        var store = new Store(offered);
        var impact = OfferImpactCalculator.Calculate(store.OfferedApp, [store.OfferedApp], NowUtc);

        var result = await store.CreateHandler().ConfirmAsync(store.OfferedApp.Id, impact.ImpactVersion);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Confirmed, store.OfferedApp.Status);
        Assert.Equal(1, store.Commits);
        Assert.Equal(0, store.Rollbacks);
    }

    [Fact]
    public async Task DeclineAsync_WhenJobIsClosed_StillSucceeds()
    {
        var store = new Store(CreateOfferedApplication(JobStatus.Closed, isHidden: false));

        var result = await store.CreateHandler().DeclineAsync(store.OfferedApp.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Declined, store.OfferedApp.Status);
        Assert.Equal(1, store.Commits);
        var notif = Assert.Single(store.Notifications);
        Assert.Equal("recruiter-1", notif.UserId);
        Assert.DoesNotContain(store.Notifications, n => n.UserId == store.OfferedApp.JobSeekerId);
    }

    private static JobApplication CreateOfferedApplication(JobStatus jobStatus, bool isHidden)
    {
        var job = new Job
        {
            Id = 10,
            RecruiterId = "recruiter-1",
            Title = "Part-time helper",
            Status = jobStatus,
            IsHidden = isHidden,
            JobType = JobType.SpecificShift,
            Vacancies = 2
        };
        var slot = new JobTimeSlot
        {
            Id = 1,
            JobId = 10,
            WorkDate = new DateOnly(2026, 11, 15),
            StartTime = TimeSpan.FromHours(8),
            EndTime = TimeSpan.FromHours(12),
            Vacancies = 2
        };
        var app = new JobApplication
        {
            Id = 55,
            JobId = 10,
            JobTimeSlotId = 1,
            JobSeekerId = "seeker-1",
            CvSnapshotUrl = "cv.pdf",
            Job = job,
            JobTimeSlot = slot,
            OfferedAtUtc = NowUtc.AddHours(-1),
            OfferExpiresAtUtc = NowUtc.AddHours(11)
        };
        app.MoveToTestStatus(ApplicationStatus.Offered);
        app.ClearDomainEvents();
        return app;
    }

    private sealed class Store(JobApplication offeredApp)
        : IApplicationRepository, ICurrentUser, IUserRepository, IUnitOfWork, IClock
    {
        public JobApplication OfferedApp { get; } = offeredApp;
        public List<Notification> Notifications { get; } = [];
        public int Commits { get; private set; }
        public int Rollbacks { get; private set; }

        public string? UserId => OfferedApp.JobSeekerId;
        public string? Email => "seeker@test.local";
        public string? Role => "JobSeeker";
        public bool IsAuthenticated => true;
        public DateTime UtcNow => NowUtc;

        public RespondToJobOfferHandler CreateHandler() => new(
            this, this, this, this, this, NullLogger<RespondToJobOfferHandler>.Instance);

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult<User?>(new User { Id = userId, AccountStatus = AccountStatus.Active });

        public Task<OfferMutationSnapshot> GetSeekerOfferMutationSnapshotAsync(
            string jobSeekerId, long applicationId, CancellationToken cancellationToken = default)
            => Task.FromResult(new OfferMutationSnapshot(
                [OfferedApp],
                OfferedApp.JobTimeSlot is null ? [] : [OfferedApp.JobTimeSlot],
                [OfferedApp],
                RecurringShifts: OfferedApp.JobRecurringShift is null ? [] : [OfferedApp.JobRecurringShift],
                Jobs: [OfferedApp.Job]));

        public Task UpdateAsync(JobApplication application, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
        {
            Notifications.Add(notification);
            return Task.CompletedTask;
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) { Commits++; return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { Rollbacks++; return Task.CompletedTask; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string jobSeekerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(JobApplication application, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string jobSeekerId, long jobTimeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? shiftId, ApplicationStatus? status, string? keyword, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddUserAsync(User user, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
