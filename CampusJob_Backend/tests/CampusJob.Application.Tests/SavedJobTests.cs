using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;
using CampusJob.Application.Features.SavedJobs.Commands.SaveJob;
using CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class SavedJobTests
{
    [Fact]
    public async Task SaveJob_ShouldThrowJobSeekerNotFound_WhenUserIdIsEmpty()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        var fakeJobRepo = new FakeJobRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new SaveJobHandler(fakeSavedRepo, fakeJobRepo, fakeUow, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new SaveJobCommand(100)));
        Assert.Equal(ErrorCode.JobSeekerNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task SaveJob_ShouldThrowJobNotFound_WhenJobDoesNotExist()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        var fakeJobRepo = new FakeJobRepository(); // Empty repo
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new SaveJobHandler(fakeSavedRepo, fakeJobRepo, fakeUow, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new SaveJobCommand(999)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task SaveJob_ShouldSaveAndCommit_WhenJobExistsAndNotAlreadySaved()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        var fakeJobRepo = new FakeJobRepository();
        fakeJobRepo.Jobs.Add(new Job { Id = 101, Title = "Part-time Staff" });
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new SaveJobHandler(fakeSavedRepo, fakeJobRepo, fakeUow, fakeUser);

        // Act
        var result = await handler.HandleAsync(new SaveJobCommand(101));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Job saved successfully.", result.Value);
        Assert.Single(fakeSavedRepo.SavedJobs);
        Assert.Equal(101, fakeSavedRepo.SavedJobs[0].JobId);
        Assert.Equal("seeker-1", fakeSavedRepo.SavedJobs[0].JobSeekerId);
        Assert.Equal(1, fakeUow.SaveCallCount);
    }

    [Fact]
    public async Task SaveJob_ShouldBeIdempotent_WhenAlreadySaved()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 101, JobSeekerId = "seeker-1", SavedAtUtc = DateTime.UtcNow });
        var fakeJobRepo = new FakeJobRepository();
        fakeJobRepo.Jobs.Add(new Job { Id = 101, Title = "Part-time Staff" });
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new SaveJobHandler(fakeSavedRepo, fakeJobRepo, fakeUow, fakeUser);

        // Act
        var result = await handler.HandleAsync(new SaveJobCommand(101));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(fakeSavedRepo.SavedJobs); // Không bị nhân bản
        Assert.Equal(0, fakeUow.SaveCallCount); // Không cần gọi save changes
    }

    [Fact]
    public async Task RemoveSavedJob_ShouldThrowSavedJobNotFound_WhenRecordDoesNotExist()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new RemoveSavedJobHandler(fakeSavedRepo, fakeUow, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new RemoveSavedJobCommand(999)));
        Assert.Equal(ErrorCode.SavedJobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task RemoveSavedJob_ShouldRemoveAndCommit_WhenRecordExists()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 101, JobSeekerId = "seeker-1", SavedAtUtc = DateTime.UtcNow });
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new RemoveSavedJobHandler(fakeSavedRepo, fakeUow, fakeUser);

        // Act
        var result = await handler.HandleAsync(new RemoveSavedJobCommand(101));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Job removed from saved list.", result.Value);
        Assert.Empty(fakeSavedRepo.SavedJobs);
        Assert.Equal(1, fakeUow.SaveCallCount);
    }

    [Fact]
    public async Task GetMySavedJobs_ShouldReturnPagedResultsWithExpiryCalculation()
    {
        // Arrange
        var fakeSavedRepo = new FakeSavedJobRepository();
        var now = DateTime.UtcNow;

        var activeJob = new Job
        {
            Id = 101,
            Title = "Active Barista",
            Address = "Q3",
            Salary = 30000m,
            Status = JobStatus.Open,
            ExpiredAtUtc = now.AddDays(10),
            Recruiter = new Recruiter { CompanyName = "Coffee A" }
        };

        var expiredJob = new Job
        {
            Id = 102,
            Title = "Expired Cashier",
            Address = "Q1",
            Salary = 28000m,
            Status = JobStatus.Closed,
            ExpiredAtUtc = now.AddDays(-2),
            Recruiter = new Recruiter { CompanyName = "Shop B" }
        };

        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 101, JobSeekerId = "seeker-1", Job = activeJob, SavedAtUtc = now.AddHours(-1) });
        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 102, JobSeekerId = "seeker-1", Job = expiredJob, SavedAtUtc = now.AddHours(-2) });

        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new GetMySavedJobsHandler(fakeSavedRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetMySavedJobsQuery(Page: 1, PageSize: 10));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalCount);
        Assert.Equal(2, result.Value.Items.Count);

        var first = result.Value.Items.First(x => x.JobId == 101);
        Assert.False(first.IsExpired);
        Assert.Equal("OPEN", first.JobStatus);

        var second = result.Value.Items.First(x => x.JobId == 102);
        Assert.True(second.IsExpired);
        Assert.Equal("CLOSED", second.JobStatus);
        Assert.False(second.IsAvailable);
    }

    [Fact]
    public async Task GetMySavedJobs_ShouldExposeIsHiddenIsAvailableAndStatusExpired()
    {
        var fakeSavedRepo = new FakeSavedJobRepository();
        var now = DateTime.UtcNow;

        var publicJob = new Job
        {
            Id = 201,
            Title = "Public Job",
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = now.AddDays(5),
            Recruiter = new Recruiter { CompanyName = "Shop A" }
        };
        var hiddenJob = new Job
        {
            Id = 202,
            Title = "Hidden Job",
            Status = JobStatus.Open,
            IsHidden = true,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = now.AddDays(5),
            Recruiter = new Recruiter { CompanyName = "Shop B" }
        };
        var statusExpiredJob = new Job
        {
            Id = 203,
            Title = "Expired By Shift Job",
            Status = JobStatus.Expired,
            IsHidden = false,
            ExpiredAtUtc = now.AddDays(5),
            Recruiter = new Recruiter { CompanyName = "Shop C" }
        };

        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 201, JobSeekerId = "seeker-1", Job = publicJob, SavedAtUtc = now });
        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 202, JobSeekerId = "seeker-1", Job = hiddenJob, SavedAtUtc = now.AddMinutes(-1) });
        fakeSavedRepo.SavedJobs.Add(new SavedJob { JobId = 203, JobSeekerId = "seeker-1", Job = statusExpiredJob, SavedAtUtc = now.AddMinutes(-2) });

        var handler = new GetMySavedJobsHandler(fakeSavedRepo, new FakeCurrentUser("seeker-1", true));
        var result = await handler.HandleAsync(new GetMySavedJobsQuery(Page: 1, PageSize: 10));

        var pub = result.Value.Items.Single(x => x.JobId == 201);
        Assert.False(pub.IsHidden);
        Assert.False(pub.IsExpired);
        Assert.True(pub.IsAvailable);

        var hid = result.Value.Items.Single(x => x.JobId == 202);
        Assert.True(hid.IsHidden);
        Assert.False(hid.IsExpired);
        Assert.False(hid.IsAvailable);

        var exp = result.Value.Items.Single(x => x.JobId == 203);
        Assert.True(exp.IsExpired);
        Assert.False(exp.IsAvailable);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; }
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated { get; }

        public FakeCurrentUser(string? userId, bool isAuthenticated)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSavedJobRepository : ISavedJobRepository
    {
        public List<SavedJob> SavedJobs { get; } = new();

        public Task<bool> ExistsAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(SavedJobs.Any(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId));

        public Task<SavedJob?> GetAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(SavedJobs.FirstOrDefault(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId));

        public Task AddAsync(SavedJob savedJob, CancellationToken cancellationToken = default)
        {
            SavedJobs.Add(savedJob);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(SavedJob savedJob, CancellationToken cancellationToken = default)
        {
            SavedJobs.Remove(savedJob);
            return Task.CompletedTask;
        }

        public Task<(IReadOnlyList<SavedJob> Items, int TotalCount)> GetMySavedJobsPagedAsync(
            string jobSeekerId, 
            int pageNumber, 
            int pageSize, 
            CancellationToken cancellationToken = default)
        {
            var userJobs = SavedJobs.Where(s => s.JobSeekerId == jobSeekerId).ToList();
            var paged = userJobs.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult< (IReadOnlyList<SavedJob>, int)>((paged, userJobs.Count));
        }
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public List<Job> Jobs { get; } = new();

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id));

        public Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id));

        public Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Jobs.Take(limit).ToList());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(new List<Category>());

        public Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Jobs);

        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(new List<Job>());

        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
