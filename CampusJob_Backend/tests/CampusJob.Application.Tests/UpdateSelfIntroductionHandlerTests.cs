using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class UpdateSelfIntroductionHandlerTests
{
    [Fact]
    public async Task HandleAsync_ShouldUpdateOnlyCurrentJobSeekersIntroduction()
    {
        var jobSeeker = new JobSeeker
        {
            Id = "jobseeker-1",
            Address = "Hanoi",
            SelfIntroduction = "Old introduction"
        };
        var repository = new FakeJobSeekerRepository(jobSeeker);
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(
            new FakeCurrentUser(jobSeeker.Id, true),
            repository,
            unitOfWork);
        using var cancellationTokenSource = new CancellationTokenSource();

        var result = await handler.HandleAsync(
            new UpdateSelfIntroductionCommand("  New introduction  "),
            cancellationTokenSource.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(jobSeeker.Id, repository.RequestedJobSeekerId);
        Assert.Equal("New introduction", jobSeeker.SelfIntroduction);
        Assert.Equal("New introduction", result.Value.SelfIntroduction);
        Assert.Equal("Hanoi", jobSeeker.Address);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
        Assert.Equal(cancellationTokenSource.Token, repository.CancellationToken);
        Assert.Equal(cancellationTokenSource.Token, unitOfWork.CancellationToken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldClearIntroduction_WhenContentIsEmpty(string? content)
    {
        var jobSeeker = new JobSeeker
        {
            Id = "jobseeker-1",
            SelfIntroduction = "Existing introduction"
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(
            new FakeCurrentUser(jobSeeker.Id, true),
            new FakeJobSeekerRepository(jobSeeker),
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateSelfIntroductionCommand(content));

        Assert.Null(jobSeeker.SelfIntroduction);
        Assert.Null(result.Value.SelfIntroduction);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HandleAsync_ShouldRejectContentOverMaximumLength_BeforeReadingProfile(bool profileExists)
    {
        var jobSeeker = new JobSeeker { Id = "jobseeker-1", SelfIntroduction = "Existing introduction" };
        var repository = new FakeJobSeekerRepository(profileExists ? jobSeeker : null);
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(
            new FakeCurrentUser("jobseeker-1", true),
            repository,
            unitOfWork);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new UpdateSelfIntroductionCommand(
                new string('a', JobSeeker.SelfIntroductionMaxLength + 1))));

        Assert.Same(ErrorCode.SelfIntroductionTooLong, exception.ErrorCode);
        Assert.Equal(2010, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal("Self-introduction cannot exceed 1000 characters.", exception.Message);
        Assert.Equal("Existing introduction", jobSeeker.SelfIntroduction);
        Assert.Null(repository.RequestedJobSeekerId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task HandleAsync_ShouldAcceptContentAtMaximumLength_AfterTrimming(string padding)
    {
        var jobSeeker = new JobSeeker { Id = "jobseeker-1" };
        var handler = CreateHandler(
            new FakeCurrentUser(jobSeeker.Id, true),
            new FakeJobSeekerRepository(jobSeeker),
            new FakeUnitOfWork());
        var content = new string('a', JobSeeker.SelfIntroductionMaxLength);

        var result = await handler.HandleAsync(
            new UpdateSelfIntroductionCommand(padding + content + padding));

        Assert.Equal(content, result.Value.SelfIntroduction);
        Assert.Equal(content, jobSeeker.SelfIntroduction);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("jobseeker-1", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task HandleAsync_ShouldRequireIdentity_BeforeValidationOrRepositoryAccess(
        string? userId, bool isAuthenticated)
    {
        var repository = new FakeJobSeekerRepository(new JobSeeker { Id = "jobseeker-1" });
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(
            new FakeCurrentUser(userId, isAuthenticated),
            repository,
            unitOfWork);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new UpdateSelfIntroductionCommand(
                new string('a', JobSeeker.SelfIntroductionMaxLength + 1))));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Null(repository.RequestedJobSeekerId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowNotFound_WhenCurrentUsersProfileDoesNotExist()
    {
        const string userId = "jobseeker-missing";
        var repository = new FakeJobSeekerRepository(null);
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(
            new FakeCurrentUser(userId, true),
            repository,
            unitOfWork);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new UpdateSelfIntroductionCommand("Introduction")));

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal(userId, repository.RequestedJobSeekerId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    private static UpdateSelfIntroductionHandler CreateHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository repository,
        IUnitOfWork unitOfWork)
    {
        return new UpdateSelfIntroductionHandler(
            currentUser,
            repository,
            unitOfWork,
            new UpdateSelfIntroductionValidator());
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        private readonly JobSeeker? _jobSeeker;

        public FakeJobSeekerRepository(JobSeeker? jobSeeker)
        {
            _jobSeeker = jobSeeker;
        }

        public string? RequestedJobSeekerId { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<JobSeeker?> GetProfileWorkspaceAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_jobSeeker);
        }

        public Task<JobSeeker?> GetForUpdateAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            RequestedJobSeekerId = jobSeekerId;
            CancellationToken = cancellationToken;
            return Task.FromResult(_jobSeeker);
        }

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_jobSeeker != null);

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerPreference?>(null);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeeekId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(Array.Empty<JobSeekerPreferredCategory>());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeSlot>>(Array.Empty<TimeSlot>());

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Array.Empty<JobSeekerSchedule>());

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Array.Empty<JobSeekerSpecificBusyDate>());

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeSlot { Id = 1, StartTime = startTime, EndTime = endTime });

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerSpecificBusyDate?>(null);

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            CancellationToken = cancellationToken;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
