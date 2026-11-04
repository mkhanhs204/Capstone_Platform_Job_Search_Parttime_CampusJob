using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public class AvailabilityMatchingTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);

    [Fact]
    public async Task GetRecommendationsAsync_ShouldReturnRankedJobs_WithExplanation()
    {
        // Arrange
        var seekerId = "seeker-01";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        // Seeker location: (21.0285, 105.8542)
        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 30000m,
            Limit: 10
        );

        // Job 1: Near seeker (21.0300, 105.8550), salary 35000 (good), category match
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 1,
            Title = "Nhân viên Barista",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" },
            Recruiter = new Recruiter { CompanyName = "Coffee House" },
            Salary = 35000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8550, 21.0300)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 }
            }
        });

        // Job 2: Farther location (21.0900, 105.9000), salary 25000 (lower)
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 2,
            Title = "Nhân viên Bán hàng",
            CategoryId = 2,
            Category = new Category { Id = 2, Name = "Bán hàng" },
            Recruiter = new Recruiter { CompanyName = "Retail Shop" },
            Salary = 25000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.9000, 21.0900)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0), Vacancies = 1 }
            }
        });

        // Preferences: Preferred category 1 (Phục vụ), Max distance 15km
        fakeSeekerRepo.Preferences = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            MaxDistanceKm = 15m,
            ExpectedSalaryMin = 30000m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m
        };
        fakeSeekerRepo.PreferredCategories.Add(new JobSeekerPreferredCategory
        {
            JobSeekerId = seekerId,
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        // Job 1 should rank first due to higher salary, category match, and closer distance
        Assert.Equal(1, result[0].JobId);
        Assert.True(result[0].MatchScore > result[1].MatchScore);
        Assert.NotNull(result[0].Explanation);
        Assert.NotEmpty(result[0].Explanation!.Highlights);
    }

    [Fact]
    public async Task GetRecommendationsAsync_ShouldExcludeJobs_ExceedingMaxDistance()
    {
        // Arrange
        var seekerId = "seeker-02";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 25000m
        );

        // Job located ~25km away (21.2000, 106.0000)
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 99,
            Title = "Việc làm xa",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Giao hàng" },
            Salary = 50000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(106.0000, 21.2000)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 1 }
            }
        });

        // Seeker has max distance of only 10km
        fakeSeekerRepo.Preferences = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            MaxDistanceKm = 10m
        };

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.Empty(result); // Excluded because distance > 10km
    }

    [Fact]
    public async Task GetRecommendationsAsync_ShouldFilterOutJobs_With100PercentScheduleConflict()
    {
        // Arrange
        var seekerId = "seeker-03";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 25000m
        );

        // Job has only 1 shift: Tomorrow from 08:00 to 12:00
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 101,
            Title = "Ca làm bị trùng lịch",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" },
            Salary = 30000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 1 }
            }
        });

        // Seeker is busy on tomorrow from 08:00 to 12:00 (Specific busy date)
        fakeSeekerRepo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            JobSeekerId = seekerId,
            BusyDate = tomorrow,
            TimeSlot = new TimeSlot { StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.Empty(result); // Filtered out because availability is 0%
    }

    [Fact]
    public async Task GetMatchingJobsHandler_ShouldUseAuthenticatedUserId_WhenNotSuppliedInQuery()
    {
        // Arrange
        const string authUserId = "auth-seeker-99";
        var fakeCurrentUser = new FakeCurrentUser(authUserId, isAuthenticated: true);
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 5,
            Title = "Việc làm sinh viên",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Văn phòng" },
            Salary = 30000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(11, 0, 0), Vacancies = 2 }
            }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);
        var handler = new GetMatchingJobsHandler(coordinator, fakeCurrentUser);

        // Query without JobSeekerId
        var query = new GetMatchingJobsQuery(JobSeekerId: null);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value);
    }

    // =========================================================================
    // Fake Repositories for Unit Testing
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated = true)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public bool IsAuthenticated { get; }
        public string? Email => null;
        public string? Role => "JobSeeker";
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public List<Job> Jobs { get; } = new();

        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Jobs);

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id));

        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Jobs.Where(j => j.RecruiterId == recruiterId).ToList());

        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public JobSeekerPreference? Preferences { get; set; }
        public List<JobSeekerPreferredCategory> PreferredCategories { get; } = new();
        public List<JobSeekerSchedule> WeeklySchedules { get; } = new();
        public List<JobSeekerSpecificBusyDate> SpecificBusyDates { get; } = new();

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Preferences);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(PreferredCategories);

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(WeeklySchedules);

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(SpecificBusyDates);

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());
        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());
        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TimeSlot>>(Array.Empty<TimeSlot>());
        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) => Task.FromResult(new TimeSlot());
        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate specificBusyDate, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerSpecificBusyDate?>(null);
        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate specificBusyDate) { }
    }
}
