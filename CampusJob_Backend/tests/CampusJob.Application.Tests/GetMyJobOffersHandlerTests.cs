using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetMyJobOffersHandlerTests
{
    [Theory]
    [InlineData(false, "seeker")]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    public async Task MissingIdentityCannotReadRepository(bool authenticated, string? id)
    {
        var actor = new ApplyForShiftTestStore { IsAuthenticated = authenticated, UserId = id };
        var repository = new Repository();
        await RejectAsync(actor, repository, new(), ErrorCode.AuthenticationRequired);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]
    [InlineData(int.MaxValue, 50)]
    public Task InvalidPaginationIsRejected(int page, int size) =>
        RejectAsync(new(), new(), new(page, size), ErrorCode.OfferInboxPaginationInvalid);

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public Task UndefinedStatusIsRejected(int status) =>
        RejectAsync(new(), new(), new(Status: (ApplicationStatus)status), ErrorCode.OfferInboxStatusInvalid);

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Deactivated)]
    public Task NonActiveAccountCannotReadOffers(AccountStatus status)
    {
        var actor = new ApplyForShiftTestStore();
        actor.User!.AccountStatus = status;
        return RejectAsync(actor, new(), new(), ErrorCode.AccountBlockedOrInactive);
    }

    [Fact]
    public Task DeletedAccountCannotReadWithOldJwt() =>
        RejectAsync(new() { User = null }, new(), new(), ErrorCode.AccountBlockedOrInactive);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MapsOwnedOfferWithOneClockAndOnlyConflictBlocksConfirm(bool conflict)
    {
        var actor = new ApplyForShiftTestStore();
        var item = new JobApplication
        {
            Id = 1, JobId = 10, JobTimeSlotId = 100, JobSeekerId = "seeker",
            Job = new Job { Title = "Hidden job", Status = JobStatus.Open, IsHidden = true, RecruiterId = "recruiter", Salary = null,
                Recruiter = new Recruiter { CompanyName = "Company" } },
            JobTimeSlot = new JobTimeSlot { WorkDate = new(2026, 11, 3), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12) },
            OfferedAtUtc = DateTime.SpecifyKind(actor.Now.AddHours(-1), DateTimeKind.Unspecified),
            OfferExpiresAtUtc = DateTime.SpecifyKind(actor.Now.AddHours(11), DateTimeKind.Unspecified), CvSnapshotUrl = "private-reference"
        };
        item.MoveToTestStatus(ApplicationStatus.Offered);
        var repository = new Repository { Items = [new(item, conflict)], Count = 7 };
        var clock = new CountingClock(actor.Now);
        var response = await new GetMyJobOffersHandler(repository, actor, actor, clock).HandleAsync(new(2, 3, ApplicationStatus.Offered));
        Assert.Equal(("seeker", ApplicationStatus.Offered, 2, 3), repository.Query);
        Assert.Equal(7, response.Value.TotalCount);
        Assert.Equal(3, response.Value.TotalPages);
        var dto = Assert.Single(response.Value.Items);
        Assert.Equal(1, dto.ApplicationId);
        Assert.Equal("Hidden job", dto.JobTitle);
        Assert.Equal("Company", dto.CompanyName);
        Assert.Null(dto.Salary);
        Assert.Equal(DateTimeKind.Utc, dto.OfferedAtUtc!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, dto.EffectiveDeadlineUtc!.Value.Kind);
        Assert.Equal(!conflict, dto.CanConfirm);
        Assert.Equal(conflict ? "CONFIRMED_SHIFT_CONFLICT" : null, dto.ConfirmBlockedReason);
        Assert.True(dto.CanDecline);
        Assert.Equal(conflict, dto.HasConfirmedShiftConflict);
        Assert.Equal(1, clock.Reads);
        Assert.Equal(0, actor.Begins);
        Assert.Equal(0, actor.Saves);
    }

    [Theory]
    [InlineData(JobStatus.Closed, JobManagerModerationStatus.NotRequired, "JOB_CLOSED")]
    [InlineData(JobStatus.Expired, JobManagerModerationStatus.NotRequired, null)]
    [InlineData(JobStatus.Expired, JobManagerModerationStatus.Rejected, "JOB_REJECTED")]
    [InlineData(JobStatus.Open, JobManagerModerationStatus.Rejected, "JOB_REJECTED")]
    [InlineData(JobStatus.Open, JobManagerModerationStatus.NotRequired, null)]
    [InlineData(JobStatus.Draft, JobManagerModerationStatus.NotRequired, "JOB_UNAVAILABLE")]
    public async Task ActiveShiftOffer_AtRecruitmentCutoff_RespectsClosureAndModeration(
        JobStatus status, JobManagerModerationStatus moderationStatus, string? reason)
    {
        var actor = new ApplyForShiftTestStore();
        var item = new JobApplication
        {
            Id = 2, JobId = 10, JobTimeSlotId = 100, JobSeekerId = "seeker",
            Job = new Job
            {
                Title = "Unavailable job",
                Status = status,
                ManagerModerationStatus = moderationStatus,
                ExpiredAtUtc = DateTime.SpecifyKind(actor.Now, DateTimeKind.Unspecified),
                RecruiterId = "recruiter",
                Recruiter = new Recruiter { CompanyName = "Company" }
            },
            JobTimeSlot = new JobTimeSlot { WorkDate = new(2026, 11, 3), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12) },
            OfferedAtUtc = actor.Now.AddHours(-1),
            OfferExpiresAtUtc = actor.Now.AddHours(11),
            CvSnapshotUrl = "private-reference"
        };
        item.MoveToTestStatus(ApplicationStatus.Offered);
        var repository = new Repository { Items = [new(item, false)], Count = 1 };
        var clock = new CountingClock(actor.Now);

        var response = await new GetMyJobOffersHandler(repository, actor, actor, clock).HandleAsync(new(1, 10, ApplicationStatus.Offered));
        var dto = Assert.Single(response.Value.Items);
        Assert.Equal(reason is null, dto.CanConfirm);
        Assert.True(dto.CanDecline);
        Assert.Equal(reason, dto.ConfirmBlockedReason);
        Assert.Equal(actor.Now, dto.ServerTimeUtc);
        Assert.Equal(DateTimeKind.Utc, dto.RecruitmentExpiresAtUtc!.Value.Kind);
        Assert.Equal(actor.Now.AddHours(11), dto.EffectiveDeadlineUtc);
        var late = await new GetMyJobOffersHandler(repository, actor, actor, new CountingClock(actor.Now.AddHours(11)))
            .HandleAsync(new());
        var expired = Assert.Single(late.Value.Items);
        Assert.Equal("OFFER_EXPIRED", expired.ConfirmBlockedReason);
        Assert.False(expired.CanConfirm || expired.CanDecline);
    }

    [Fact]
    public async Task EmptyInboxReturnsPaginationMetadata()
    {
        var actor = new ApplyForShiftTestStore();
        var result = await new GetMyJobOffersHandler(new Repository(), actor, actor, actor).HandleAsync(new());
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        Assert.Equal(1, result.Value.PageNumber);
        Assert.Equal(20, result.Value.PageSize);
    }

    private static async Task RejectAsync(ApplyForShiftTestStore actor, Repository repository, GetMyJobOffersQuery query, ErrorCode code)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => new GetMyJobOffersHandler(repository, actor, actor, actor).HandleAsync(query));
        Assert.Same(code, error.ErrorCode);
        Assert.Null(repository.Query);
        Assert.Equal(0, actor.Begins);
        Assert.Equal(0, actor.Saves);
    }

    private sealed class CountingClock(DateTime now) : IClock
    {
        public int Reads { get; private set; }
        public DateTime UtcNow { get { Reads++; return now; } }
    }

    private sealed class Repository : IApplicationRepository
    {
        public IReadOnlyList<OfferInboxEntry> Items { get; set; } = [];
        public int Count { get; set; }
        public (string, ApplicationStatus?, int, int)? Query { get; private set; }
        public Task<(IReadOnlyList<OfferInboxEntry> Items, int TotalCount)> GetMyOffersPagedAsync(string id, ApplicationStatus? status, int page, int size, CancellationToken token)
        { Query = (id, status, page, size); return Task.FromResult((Items, Count)); }
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task AddAsync(JobApplication item, CancellationToken token) => throw new NotSupportedException();
        public Task UpdateAsync(JobApplication item, CancellationToken token) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string id, long shift, CancellationToken token) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long job, long? shift, ApplicationStatus? status, string? keyword, int page, int size, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> ids, CancellationToken token) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long job, long app, CancellationToken token) => throw new NotSupportedException();
    }
}
