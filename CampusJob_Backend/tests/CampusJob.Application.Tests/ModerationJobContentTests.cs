using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class ModerationJobContentTests
{
    [Theory]
    [InlineData(ModerationActionAction.Approve, JobManagerModerationStatus.Approved)]
    [InlineData(ModerationActionAction.Reject, JobManagerModerationStatus.Rejected)]
    public async Task Moderate_UpdatesJobAndRecordsActorAndStatusInOneSave(
        ModerationActionAction action, JobManagerModerationStatus status)
    {
        var store = new Store();
        using var cancellation = new CancellationTokenSource();

        var result = await new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
            new() { Action = action, ExpectedVersion = store.Job!.Version, Reason = "  Reason  " },
            "manager-1", true, cancellation.Token);

        Assert.Equal(42, result.Value);
        Assert.Equal(status, store.Job.ManagerModerationStatus);
        Assert.Equal(JobStatus.Draft, store.Job.Status);
        var audit = Assert.Single(store.Actions);
        Assert.Equal("manager-1", audit.ModeratorId);
        Assert.Null(audit.ReportId);
        Assert.Equal(ModerationActionContentType.Job, audit.ContentType);
        Assert.Equal("42", audit.TargetId);
        Assert.Equal(action, audit.Action);
        Assert.Equal("Reason", audit.Reason);
        Assert.Equal("Pending", audit.PreviousStatus);
        Assert.Equal(status.ToString(), audit.NewStatus);
        Assert.Equal(1, store.Saves);
        Assert.Equal(cancellation.Token, store.LastSaveToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Moderate_RejectsStaleVersionOrAlreadyReviewedJobWithoutAudit(bool staleVersion)
    {
        var store = new Store();
        var expectedVersion = store.Job!.Version;
        if (staleVersion)
            store.Job.Version = Guid.NewGuid();
        else
            store.Job.ManagerModerationStatus = JobManagerModerationStatus.Approved;

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = ModerationActionAction.Reject, ExpectedVersion = expectedVersion, Reason = "Spam" },
                "manager", true));

        Assert.Same(ErrorCode.ConcurrencyConflict, exception.ErrorCode);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData("", true, 1001)]
    [InlineData("recruiter", false, 6015)]
    public async Task Moderate_RequiresAuthenticatedManagerBeforeReadingJob(
        string userId, bool isManager, int expectedErrorCode)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = ModerationActionAction.Approve, ExpectedVersion = store.Job!.Version },
                userId, isManager));

        Assert.Equal(expectedErrorCode, exception.ErrorCode.Code);
        Assert.Equal(0, store.JobReads);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Moderate_RejectsMissingActionBeforeCheckingVersion()
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new(), "manager", true));

        Assert.Same(ErrorCode.ModerationActionInvalid, exception.ErrorCode);
        Assert.Equal(0, store.JobReads);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData(ModerationActionAction.Hide)]
    [InlineData(ModerationActionAction.Block)]
    [InlineData((ModerationActionAction)99)]
    public async Task Moderate_RejectsUnsupportedActionsBeforeCheckingVersion(ModerationActionAction action)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = action }, "manager", true));

        Assert.Same(ErrorCode.ModerationActionInvalid, exception.ErrorCode);
        Assert.Equal(0, store.JobReads);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Moderate_RejectsMissingVersionWithoutReadingOrSaving()
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = ModerationActionAction.Approve }, "manager", true));

        Assert.Same(ErrorCode.ModerationVersionRequired, exception.ErrorCode);
        Assert.Equal(0, store.JobReads);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Moderate_RejectsBlankRejectionReasonWithoutChangingJob()
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = ModerationActionAction.Reject, ExpectedVersion = store.Job!.Version, Reason = "  " },
                "manager", true));

        Assert.Same(ErrorCode.ModerationReasonRequired, exception.ErrorCode);
        Assert.Equal(JobManagerModerationStatus.Pending, store.Job!.ManagerModerationStatus);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Moderate_ReportsMissingJobWithoutSavingAudit()
    {
        var store = new Store { Job = null };
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ModerationJobContentHandler(store, store, new()).HandleAsync(42,
                new() { Action = ModerationActionAction.Approve, ExpectedVersion = Guid.NewGuid() },
                "manager", true));

        Assert.Same(ErrorCode.JobNotFound, exception.ErrorCode);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task PendingJobs_ReturnsVersionAndCursorForNextPage()
    {
        var store = new Store();
        var version = Guid.NewGuid();
        store.PendingJobs.AddRange([
            new() { Id = 10, Version = version }, new() { Id = 9 }, new() { Id = 8 }
        ]);

        var result = await new GetPendingJobsHandler(store).HandleAsync(
            new() { Limit = 2 }, "manager", true);

        Assert.Equal(new long[] { 10, 9 }, result.Value.Items.Select(job => job.Id));
        Assert.Equal(version, result.Value.Items[0].Version);
        Assert.True(result.Value.HasMore);
        Assert.Equal(9L, result.Value.NextAfterId);

        var nextPage = await new GetPendingJobsHandler(store).HandleAsync(
            new() { Limit = 2, AfterId = result.Value.NextAfterId }, "manager", true);

        Assert.Equal(8, Assert.Single(nextPage.Value.Items).Id);
        Assert.False(nextPage.Value.HasMore);
        Assert.Null(nextPage.Value.NextAfterId);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(51, null)]
    [InlineData(10, 0L)]
    public async Task PendingJobs_RejectsInvalidPagination(int limit, long? afterId)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetPendingJobsHandler(store).HandleAsync(new() { Limit = limit, AfterId = afterId },
                "manager", true));

        Assert.Same(ErrorCode.ModerationPaginationInvalid, exception.ErrorCode);
    }

    private sealed class Store : IModerationRepository, IUnitOfWork
    {
        public Job? Job { get; init; } = new() { Id = 42, ManagerModerationStatus = JobManagerModerationStatus.Pending };
        public List<ModerationAction> Actions { get; } = [];
        public List<ModerationDto> PendingJobs { get; } = [];
        public int Saves { get; private set; }
        public int JobReads { get; private set; }
        public CancellationToken LastSaveToken { get; private set; }

        public Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(
            long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModerationDto>>(PendingJobs
                .Where(job => !afterId.HasValue || job.Id < afterId.Value)
                .OrderByDescending(job => job.Id).Take(take).ToList());

        public Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default)
        {
            JobReads++;
            return Task.FromResult(Job?.Id == id ? Job : null);
        }

        public Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(long? afterId, int take,
            ModerationJobFilters filters, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task CreateModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default)
        {
            Actions.Add(action);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            LastSaveToken = cancellationToken;
            return Task.FromResult(1);
        }

        public Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CampusJob.Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
