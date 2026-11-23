using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetJobsListHandlerTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);

    [Fact]
    public async Task HandleAsync_ShouldMapCriteriaAndReturnPaginatedResult_WhenNoFiltersApplied()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        fakeRepo.JobsToReturn.Add(CreateSampleJob(1, "Barista", 30000m, false, 10.7721, 106.6800));
        fakeRepo.JobsToReturn.Add(CreateSampleJob(2, "Cashier", 35000m, true, 10.7730, 106.6810));

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);
        var query = new GetJobsListQuery();

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.TotalCount);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(1, result.Value.PageNumber);
        Assert.Equal(10, result.Value.PageSize);
        // By default, urgent jobs come first
        var items = result.Value.Items.ToList();
        Assert.Equal(2, items[0].Id);
        Assert.True(items[0].Urgent);
    }

    [Fact]
    public async Task HandleAsync_ShouldFilterOutJobsBeyondRadiusKm_WhenLocationAndRadiusProvided()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        // User is at District 3, HCMC (10.7721, 106.6800)
        // Job 1: Same location (~0 km)
        fakeRepo.JobsToReturn.Add(CreateSampleJob(1, "Nearby Job", 30000m, false, 10.7721, 106.6800));
        // Job 2: Hanoi (~1140 km away)
        fakeRepo.JobsToReturn.Add(CreateSampleJob(2, "Far Away Job", 35000m, false, 21.0285, 105.8542));

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);
        var query = new GetJobsListQuery(
            Latitude: 10.7721,
            Longitude: 106.6800,
            RadiusKm: 5.0
        );

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var items = result.Value.Items.ToList();
        Assert.Single(items);
        Assert.Equal(1, items[0].Id);
        Assert.NotNull(items[0].DistanceKm);
        Assert.True(items[0].DistanceKm <= 5.0);
    }

    [Fact]
    public async Task HandleAsync_ShouldSortBySalary_AscendingAndDescending()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        fakeRepo.JobsToReturn.Add(CreateSampleJob(1, "Job Low", 25000m, false, 10.77, 106.68));
        fakeRepo.JobsToReturn.Add(CreateSampleJob(2, "Job High", 50000m, false, 10.77, 106.68));
        fakeRepo.JobsToReturn.Add(CreateSampleJob(3, "Job Mid", 35000m, false, 10.77, 106.68));

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);

        // Act - Ascending
        var ascQuery = new GetJobsListQuery(SortBy: "salary", SortOrder: "asc");
        var ascResult = await handler.HandleAsync(ascQuery);

        // Assert - Ascending
        Assert.True(ascResult.IsSuccess);
        var ascItems = ascResult.Value.Items.ToList();
        Assert.Equal(3, ascItems.Count);
        Assert.Equal(1, ascItems[0].Id); // 25000
        Assert.Equal(3, ascItems[1].Id); // 35000
        Assert.Equal(2, ascItems[2].Id); // 50000

        // Act - Descending
        var descQuery = new GetJobsListQuery(SortBy: "salary", SortOrder: "desc");
        var descResult = await handler.HandleAsync(descQuery);

        // Assert - Descending
        Assert.True(descResult.IsSuccess);
        var descItems = descResult.Value.Items.ToList();
        Assert.Equal(2, descItems[0].Id); // 50000
        Assert.Equal(3, descItems[1].Id); // 35000
        Assert.Equal(1, descItems[2].Id); // 25000
    }

    [Fact]
    public async Task HandleAsync_ShouldFilterAndSortByEquivalentHourlyRate_AcrossSalaryTypes()
    {
        var fakeRepo = new FakeJobRepository();
        // 1. Shift job: 140,000 VND / 4h shift = 35,000 VND/h
        var shiftJob = CreateSampleJob(1, "Shift 35k/h", 140000m, false, 10.77, 106.68);
        shiftJob.SalaryType = SalaryType.Shift;

        // 2. Daily job: 240,000 VND / 8h day (2 shifts x 4h on same day) = 30,000 VND/h
        var dailyJob = CreateSampleJob(2, "Daily 30k/h", 240000m, false, 10.77, 106.68);
        dailyJob.SalaryType = SalaryType.Daily;
        dailyJob.JobTimeSlots.Add(new JobTimeSlot
        {
            Id = 201,
            JobId = 2,
            WorkDate = dailyJob.JobTimeSlots.First().WorkDate,
            StartTime = new TimeSpan(13, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            Vacancies = 2,
            Applications = new List<ApplicationEntity>()
        });

        // 3. Monthly job: 2,000,000 VND / 80h = 25,000 VND/h
        var monthlyJob = CreateSampleJob(3, "Monthly 25k/h", 2000000m, false, 10.77, 106.68);
        monthlyJob.SalaryType = SalaryType.Monthly;

        // 4. Hourly job: 50,000 VND/h
        var hourlyJob = CreateSampleJob(4, "Hourly 50k/h", 50000m, false, 10.77, 106.68);
        hourlyJob.SalaryType = SalaryType.Hourly;

        fakeRepo.JobsToReturn.AddRange([shiftJob, dailyJob, monthlyJob, hourlyJob]);

        var handler = new GetJobsListHandler(fakeRepo, new FakeCurrentUser(null, false));

        // Filter 28,000 - 40,000 VND/h => only Shift (35k/h) and Daily (30k/h) match!
        var filtered = await handler.HandleAsync(new GetJobsListQuery(MinSalary: 28000m, MaxSalary: 40000m));
        Assert.True(filtered.IsSuccess);
        Assert.Equal([1L, 2L], filtered.Value.Items.Select(x => x.Id).OrderBy(x => x).ToArray());

        // Sort desc by salary => Hourly 50k/h (4) > Shift 35k/h (1) > Daily 30k/h (2) > Monthly 25k/h (3)
        var sorted = await handler.HandleAsync(new GetJobsListQuery(SortBy: "salary", SortOrder: "desc"));
        Assert.True(sorted.IsSuccess);
        Assert.Equal([4L, 1L, 2L, 3L], sorted.Value.Items.Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task HandleAsync_ShouldSortByDistance_WhenCoordinatesProvided()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        // User at (10.7700, 106.6800)
        // Job 1: ~1.1 km away
        fakeRepo.JobsToReturn.Add(CreateSampleJob(1, "Job Farther", 30000m, false, 10.7800, 106.6800));
        // Job 2: ~0.2 km away
        fakeRepo.JobsToReturn.Add(CreateSampleJob(2, "Job Closer", 30000m, false, 10.7720, 106.6800));

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);
        var query = new GetJobsListQuery(
            Latitude: 10.7700,
            Longitude: 106.6800,
            SortBy: "distance",
            SortOrder: "asc"
        );

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var items = result.Value.Items.ToList();
        Assert.Equal(2, items[0].Id); // Closer first
        Assert.Equal(1, items[1].Id);
    }

    [Fact]
    public async Task HandleAsync_ShouldPopulateIsSavedTrue_WhenJobIsBookmarkedByCurrentUser()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        fakeRepo.JobsToReturn.Add(CreateSampleJob(101, "Job Saved", 30000m, false, 10.77, 106.68));
        fakeRepo.JobsToReturn.Add(CreateSampleJob(102, "Job Unsaved", 30000m, false, 10.77, 106.68));
        fakeRepo.SavedJobIds.Add(101);

        var fakeUser = new FakeCurrentUser("seeker-42", true);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);
        var query = new GetJobsListQuery();

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var job101 = result.Value.Items.First(x => x.Id == 101);
        var job102 = result.Value.Items.First(x => x.Id == 102);
        Assert.True(job101.IsSaved);
        Assert.False(job102.IsSaved);
    }

    [Fact]
    public async Task HandleAsync_ShouldCalculateAvailableShiftsCountCorrectly()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var job = CreateSampleJob(1, "Multi Shift Job", 30000m, false, 10.77, 106.68);
        job.JobTimeSlots.Clear();

        // Shift 1: Vacancies = 2, occupied = 2 Confirmed -> 0 available
        var fullShift = new JobTimeSlot
        {
            Id = 501,
            JobId = 1,
            WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 2,
            Applications = new List<ApplicationEntity>
            {
                CreateApplication(1, 501, ApplicationStatus.Confirmed),
                CreateApplication(2, 501, ApplicationStatus.Confirmed)
            }
        };

        // Shift 2: Vacancies = 3, occupied = 1 Confirmed -> 2 available (count as 1 available shift)
        var availableShift = new JobTimeSlot
        {
            Id = 502,
            JobId = 1,
            WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            StartTime = new TimeSpan(13, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            Vacancies = 3,
            Applications = new List<ApplicationEntity>
            {
                CreateApplication(3, 502, ApplicationStatus.Confirmed)
            }
        };

        job.JobTimeSlots.Add(fullShift);
        job.JobTimeSlots.Add(availableShift);
        fakeRepo.JobsToReturn.Add(job);

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetJobsListQuery());

        // Assert
        Assert.True(result.IsSuccess);
        var items = result.Value.Items.ToList();
        Assert.Equal(1, items[0].AvailableShiftsCount);
        // The displayed occurrence must still have available seats.
        Assert.Equal(availableShift.WorkDate, items[0].NextWorkDate);
    }

    [Fact]
    public async Task HandleAsync_ShouldPaginateProperly_WithPageAndPageSize()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        for (int i = 1; i <= 15; i++)
        {
            fakeRepo.JobsToReturn.Add(CreateSampleJob(i, $"Job {i}", 30000m + i, false, 10.77, 106.68));
        }

        var fakeUser = new FakeCurrentUser(null, false);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);
        var query = new GetJobsListQuery(Page: 2, PageSize: 5);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(15, result.Value.TotalCount);
        Assert.Equal(2, result.Value.PageNumber);
        Assert.Equal(5, result.Value.PageSize);
        Assert.Equal(5, result.Value.Items.Count);
        Assert.Equal(3, result.Value.TotalPages);
    }

    [Fact]
    public async Task HandleAsync_ShouldPassAllFilterParametersToRepositoryCriteria()
    {
        // Arrange
        var fakeRepo = new FakeJobRepository();
        var fakeUser = new FakeCurrentUser("seeker-1", true);
        var handler = new GetJobsListHandler(fakeRepo, fakeUser);

        var workDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var startTime = new TimeSpan(9, 0, 0);
        var endTime = new TimeSpan(14, 0, 0);

        var query = new GetJobsListQuery(
            Keyword: "pha che",
            CategoryId: 2,
            MinSalary: 25000m,
            MaxSalary: 45000m,
            Urgent: true,
            WorkDate: workDate,
            StartTime: startTime,
            EndTime: endTime
        );

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(fakeRepo.LastCapturedCriteria);
        Assert.Equal("pha che", fakeRepo.LastCapturedCriteria.Keyword);
        Assert.Equal(2, fakeRepo.LastCapturedCriteria.CategoryId);
        Assert.Equal(25000m, fakeRepo.LastCapturedCriteria.MinSalary);
        Assert.Equal(45000m, fakeRepo.LastCapturedCriteria.MaxSalary);
        Assert.True(fakeRepo.LastCapturedCriteria.Urgent);
        Assert.Equal(workDate, fakeRepo.LastCapturedCriteria.WorkDate);
        Assert.Equal(startTime, fakeRepo.LastCapturedCriteria.StartTime);
        Assert.Equal(endTime, fakeRepo.LastCapturedCriteria.EndTime);
    }

    // =========================================================================
    // HELPER METHODS & FAKES
    // =========================================================================

    private static Job CreateSampleJob(long id, string title, decimal salary, bool urgent, double lat, double lng)
    {
        return new Job
        {
            Id = id,
            Title = title,
            Description = "Sample description",
            Requirements = "Sample requirements",
            Urgent = urgent,
            Address = "Sample address",
            Location = GeoFactory.CreatePoint(new Coordinate(lng, lat)),
            Salary = salary,
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            CreatedAtUtc = DateTime.UtcNow.AddMinutes(-id),
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "F&B" },
            RecruiterId = "rec-1",
            Recruiter = new Recruiter
            {
                Id = "rec-1",
                CompanyName = "Coffee Corp",
                CompanyAddress = "Sample address",
                LogoUrl = "https://example.com/logo.png"
            },
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    Id = id * 100,
                    JobId = id,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2,
                    Applications = new List<ApplicationEntity>()
                }
            }
        };
    }

    private static ApplicationEntity CreateApplication(long id, long slotId, ApplicationStatus status)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = 1,
            JobTimeSlotId = slotId,
            JobSeekerId = $"seeker-{id}"
        };
        app.MoveToTestStatus(status);
        return app;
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
        public List<Job> JobsToReturn { get; } = new();
        public HashSet<long> SavedJobIds { get; } = new();
        public JobSearchCriteriaDto? LastCapturedCriteria { get; private set; }

        public Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default)
        {
            LastCapturedCriteria = criteria;
            return Task.FromResult<IReadOnlyList<Job>>(JobsToReturn);
        }

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SavedJobIds);
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(JobsToReturn);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
