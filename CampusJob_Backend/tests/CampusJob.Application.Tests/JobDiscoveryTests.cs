using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Categories.Queries.GetCategories;
using CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class JobDiscoveryTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);

    [Fact]
    public async Task GetCategories_ShouldReturnActiveJobCountPerCategory()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var category1 = new Category
        {
            Id = 1,
            Name = "F&B",
            Description = "Food and Beverage",
            Jobs = new List<Job>
            {
                new()
                {
                    Id = 10,
                    Status = JobStatus.Open,
                    IsHidden = false,
                    AiModerationStatus = JobAiModerationStatus.Approved,
                    ManagerModerationStatus = JobManagerModerationStatus.Approved,
                    JobTimeSlots = new List<JobTimeSlot>
                    {
                        new() { WorkDate = today.AddDays(1), Vacancies = 2, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) }
                    }
                },
                new() { Id = 11, Status = JobStatus.Open, IsHidden = true, AiModerationStatus = JobAiModerationStatus.Approved, ManagerModerationStatus = JobManagerModerationStatus.Approved }, // hidden -> not active
                new() { Id = 12, Status = JobStatus.Closed, IsHidden = false, AiModerationStatus = JobAiModerationStatus.Approved, ManagerModerationStatus = JobManagerModerationStatus.Approved } // closed -> not active
            }
        };
        var category2 = new Category
        {
            Id = 2,
            Name = "Retail",
            Description = "Retail and supermarket",
            Jobs = new List<Job>
            {
                new()
                {
                    Id = 20,
                    Status = JobStatus.Open,
                    IsHidden = false,
                    AiModerationStatus = JobAiModerationStatus.Approved,
                    ManagerModerationStatus = JobManagerModerationStatus.Approved,
                    JobTimeSlots = new List<JobTimeSlot>
                    {
                        new() { WorkDate = today.AddDays(1), Vacancies = 2, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) }
                    }
                },
                new()
                {
                    Id = 21,
                    Status = JobStatus.Open,
                    IsHidden = false,
                    AiModerationStatus = JobAiModerationStatus.Approved,
                    ManagerModerationStatus = JobManagerModerationStatus.Approved,
                    JobTimeSlots = new List<JobTimeSlot>
                    {
                        new() { WorkDate = today.AddDays(2), Vacancies = 1, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0) }
                    }
                }
            }
        };
        fakeRepo.Categories.AddRange(new[] { category1, category2 });

        var handler = new GetCategoriesHandler(fakeRepo);

        // Act
        var result = await handler.HandleAsync(new GetCategoriesQuery());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(1, result.Value[0].TotalActiveJobs);
        Assert.Equal(2, result.Value[1].TotalActiveJobs);
    }

    [Fact]
    public async Task GetJobDetail_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var fakeUser = new FakeCurrentUser("user-1", true);
        var handler = new GetJobDetailHandler(fakeRepo, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobDetailQuery(999)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Theory]
    [InlineData(JobStatus.Draft, false)]
    [InlineData(JobStatus.Closed, false)]
    [InlineData(JobStatus.Open, true)] // IsHidden = true
    public async Task GetJobDetail_ShouldThrowAppException_WhenJobIsNotOpenOrIsHidden(JobStatus status, bool isHidden)
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        fakeRepo.JobDetail = CreateSampleJob(100, status, isHidden);
        var fakeUser = new FakeCurrentUser("user-1", true);
        var handler = new GetJobDetailHandler(fakeRepo, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobDetailQuery(100)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task GetJobDetail_ShouldReturnFullDetailWithCalculatedVacanciesAndUserFlags()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var job = CreateSampleJob(101, JobStatus.Open, false);
        fakeRepo.JobDetail = job;
        fakeRepo.SavedJobIds.Add((101, "seeker-123"));
        fakeRepo.AppliedJobIds.Add((101, "seeker-123"));

        var fakeUser = new FakeCurrentUser("seeker-123", true);
        var handler = new GetJobDetailHandler(fakeRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetJobDetailQuery(101));

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(101, dto.Id);
        Assert.Equal("Barista Part-time", dto.Title);
        Assert.True(dto.IsSaved);
        Assert.True(dto.HasApplied);
        Assert.Equal(10.7721, dto.Latitude);
        Assert.Equal(106.6800, dto.Longitude);
        Assert.Single(dto.Shifts);

        // Shift had vacancies = 3, occupied = 1 confirmed -> remaining = 2
        Assert.Equal(3, dto.Shifts[0].Vacancies);
        Assert.Equal(2, dto.Shifts[0].RemainingVacancies);
        Assert.Empty(dto.RequiredSkills);
        Assert.Equal("18-25 years old", dto.Requirements);
    }

    [Theory]
    [InlineData(JobAiModerationStatus.Pending, JobManagerModerationStatus.NotRequired)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.Pending)]
    [InlineData(JobAiModerationStatus.Rejected, JobManagerModerationStatus.Approved)]
    [InlineData(JobAiModerationStatus.Approved, JobManagerModerationStatus.Rejected)]
    public async Task GetJobDetailRejectsUnapprovedModeration(
        JobAiModerationStatus aiStatus, JobManagerModerationStatus managerStatus)
    {
        var job = CreateSampleJob(101, JobStatus.Open, false);
        job.AiModerationStatus = aiStatus;
        job.ManagerModerationStatus = managerStatus;
        var handler = new GetJobDetailHandler(
            new FakeJobRepository { JobDetail = job }, new FakeCurrentUser("user", true));

        var exception = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobDetailQuery(101)));

        Assert.Same(ErrorCode.JobNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task GetJobDetailAllowsFlaggedJobAfterManagerApproval()
    {
        var job = CreateSampleJob(101, JobStatus.Open, false);
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        var handler = new GetJobDetailHandler(
            new FakeJobRepository { JobDetail = job }, new FakeCurrentUser("user", true));

        var result = await handler.HandleAsync(new GetJobDetailQuery(101));

        Assert.Equal(101, result.Value.Id);
    }

    [Fact]
    public async Task GetFeaturedJobs_ShouldReturnTopJobsWithNextShiftAndAvailableCount()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var job1 = CreateSampleJob(201, JobStatus.Open, false);
        job1.Urgent = true;
        fakeRepo.FeaturedJobs.Add(job1);

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetFeaturedJobsHandler(fakeRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetFeaturedJobsQuery(6));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        var item = result.Value[0];
        Assert.Equal(201, item.Id);
        Assert.True(item.Urgent);
        Assert.False(item.IsSaved);
        Assert.Equal(1, item.AvailableShiftsCount);
        Assert.NotNull(item.NextWorkDate);
    }

    // =========================================================================
    // HELPER & FAKE REPOSITORIES
    // =========================================================================

    private static Job CreateSampleJob(long id, JobStatus status, bool isHidden)
    {
        var job = new Job
        {
            Id = id,
            Title = "Barista Part-time",
            Description = "Make coffee and serve customers",
            Requirements = "18-25 years old",
            Urgent = true,
            Address = "86 Cao Thang, Q3, TP.HCM",
            Location = GeoFactory.CreatePoint(new Coordinate(106.6800, 10.7721)),
            Salary = 30000m,
            Status = status,
            IsHidden = isHidden,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = DateTime.UtcNow,
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "F&B" },
            RecruiterId = "rec-1",
            Recruiter = new Recruiter
            {
                Id = "rec-1",
                CompanyName = "Coffee House",
                CompanyAddress = "86 Cao Thang",
                LogoUrl = "https://example.com/logo.png"
            }
        };

        var shift = new JobTimeSlot
        {
            Id = 501,
            JobId = id,
            WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 3,
            Applications = new List<ApplicationEntity>
            {
                new()
                {
                    Id = 901,
                    JobId = id,
                    JobTimeSlotId = 501,
                    JobSeekerId = "other-seeker"
                }
            }
        };
        shift.Applications.First().MoveToTestStatus(ApplicationStatus.Confirmed);

        job.JobTimeSlots.Add(shift);
        job.JobCandidateCriteria.Add(new JobCandidateCriterion
        {
            Id = 1,
            JobId = id,
            CriterionName = "Age",
            CriterionValue = "18-25",
            IsRequired = true
        });

        return job;
    }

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

    private sealed class FakeJobRepository : IJobRepository
    {
        public List<Category> Categories { get; } = new();
        public Job? JobDetail { get; set; }
        public List<Job> FeaturedJobs { get; } = new();
        public HashSet<(long JobId, string SeekerId)> SavedJobIds { get; } = new();
        public HashSet<(long JobId, string SeekerId)> AppliedJobIds { get; } = new();

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(JobDetail?.Id == id ? JobDetail : null);

        public Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(JobDetail?.Id == id ? JobDetail : null);

        public Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(FeaturedJobs.Take(limit).ToList());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Categories);

        public Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(SavedJobIds.Contains((jobId, jobSeekerId)));

        public Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AppliedJobIds.Contains((jobId, jobSeekerId)));

        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(FeaturedJobs);

        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(new List<Job>());

        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
