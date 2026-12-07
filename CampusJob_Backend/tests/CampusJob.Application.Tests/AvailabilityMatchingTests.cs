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

    [Theory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task RecommendationCountUsesRemainingTargetsIncludingCompletedReservations(JobType type)
    {
        var jobs = new FakeJobRepository();
        var now = DateTime.UtcNow;
        var date = DateOnly.FromDateTime(now.AddDays(2));
        var job = new Job { Id=10, JobType=type, IsRemote=true, Salary=30000, Vacancies=2, Deadline=now.AddDays(10) };
        if (type == JobType.SpecificShift)
            job.JobTimeSlots = [new(){Id=11,JobId=10,WorkDate=date,StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1},
                new(){Id=12,JobId=10,WorkDate=date.AddDays(1),StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1}];
        if (type == JobType.RecurringParttime)
            job.RecurringShifts = [new(){Id=11,JobId=10,StartDate=date,EndDate=date.AddDays(5),DaysOfWeek="[1,2,3,4,5,6,7]",StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1},
                new(){Id=12,JobId=10,StartDate=date,EndDate=date.AddDays(5),DaysOfWeek="[1,2,3,4,5,6,7]",StartTime=TimeSpan.FromHours(13),EndTime=TimeSpan.FromHours(17),Vacancies=1}];
        var completed = new CampusJob.Domain.Entities.Application { Id=1,JobId=10,Job=job,
            JobTimeSlotId=type==JobType.SpecificShift?11:null,JobRecurringShiftId=type==JobType.RecurringParttime?11:null };
        completed.MoveToTestStatus(ApplicationStatus.Completed);
        job.Applications.Add(completed); jobs.Jobs.Add(job);
        var rows = await new MatchingCoordinator(jobs,new FakeJobSeekerRepository()).GetRecommendationsAsync(new(Latitude:0,Longitude:0));
        Assert.Equal(1,Assert.Single(rows).AvailableShiftsCount);
    }

    [Fact]
    public async Task PreviousSundayOvernightBusySlotBlocksMondayMorning()
    {
        var jobs = new FakeJobRepository(); var seeker = new FakeJobSeekerRepository();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        while(date.DayOfWeek!=DayOfWeek.Monday)date=date.AddDays(1);
        jobs.Jobs.Add(new Job { Id=1, IsRemote=true, Salary=30000, JobTimeSlots=[new(){Id=11,JobId=1,WorkDate=date,StartTime=TimeSpan.FromHours(1),EndTime=TimeSpan.FromHours(3),Vacancies=1}] });
        seeker.WeeklySchedules.Add(new(){DayOfWeek=ScheduleDay.Sunday,JobSeekerBusySlots=[new(){TimeSlot=new(){StartTime=TimeSpan.FromHours(22),EndTime=TimeSpan.FromHours(2)}}]});
        var rows = await new MatchingCoordinator(jobs,seeker).GetRecommendationsAsync(new(JobSeekerId:"owner",Latitude:0,Longitude:0));
        Assert.Empty(rows);
    }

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

    [Fact]
    public async Task GetRecommendationsAsync_ShouldMatchRecurringJob_WhenCandidateScheduleIsFree()
    {
        // Arrange
        var seekerId = "seeker-recurring-01";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 25000m
        );

        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 201,
            Title = "Nhân viên trực tổng đài part-time",
            JobType = JobType.RecurringParttime,
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "CSKH" },
            Salary = 28000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            RecurringShifts = new List<JobRecurringShift>
            {
                new()
                {
                    Id = 1,
                    ShiftName = "Ca tối (18:00 – 22:00)",
                    DaysOfWeek = "[1,3,5]", // T2, T4, T6
                    StartTime = new TimeSpan(18, 0, 0),
                    EndTime = new TimeSpan(22, 0, 0),
                    StartDate = today.AddDays(2),
                    EndDate = today.AddDays(30),
                    Vacancies = 2
                }
            }
        });

        fakeSeekerRepo.Preferences = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            MaxDistanceKm = 10m,
            ExpectedSalaryMin = 25000m
        };
        // Seeker đã cấu hình lịch nhận việc (ví dụ: không nhận sáng T2 08-10h, còn các buổi tối T2/T4/T6 đều nhận)
        fakeSeekerRepo.WeeklySchedules.Add(new JobSeekerSchedule
        {
            JobSeekerId = seekerId,
            DayOfWeek = ScheduleDay.Monday,
            JobSeekerBusySlots = new List<JobSeekerBusySlot>
            {
                new() { TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) } }
            }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.Single(result);
        Assert.Equal(201, result[0].JobId);
        Assert.Equal(JobType.RecurringParttime, result[0].JobType);
        Assert.True(result[0].Explanation?.IsScheduleApplicable);
        Assert.False(result[0].Explanation?.IsSeekerScheduleMissing);
        Assert.Equal(1.0, result[0].Explanation?.ScheduleScore);
        Assert.Contains(result[0].Explanation!.Highlights, h => h.Contains("Khớp 100% lịch nhận việc"));
    }

    [Fact]
    public async Task GetRecommendationsAsync_ShouldFilterOutRecurringJob_WhenScheduleConflicts()
    {
        // Arrange
        var seekerId = "seeker-recurring-busy";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 25000m
        );

        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 202,
            Title = "Nhân viên trực fanpage cố định",
            JobType = JobType.RecurringParttime,
            CategoryId = 1,
            Salary = 30000m,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            RecurringShifts = new List<JobRecurringShift>
            {
                new()
                {
                    Id = 2,
                    ShiftName = "Ca sáng (08:00 – 12:00)",
                    DaysOfWeek = "[1]", // Chỉ làm Thứ Hai
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    StartDate = today.AddDays(2),
                    EndDate = today.AddDays(30),
                    Vacancies = 1
                }
            }
        });

        // Seeker is busy every Monday 08:00 - 12:00
        var mondaySchedule = new JobSeekerSchedule
        {
            JobSeekerId = seekerId,
            DayOfWeek = ScheduleDay.Monday,
            JobSeekerBusySlots = new List<JobSeekerBusySlot>
            {
                new()
                {
                    TimeSlot = new TimeSlot { StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) }
                }
            }
        };
        fakeSeekerRepo.WeeklySchedules.Add(mondaySchedule);

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.Empty(result); // 100% conflict -> filtered out
    }

    [Fact]
    public async Task GetRecommendationsAsync_ShouldMatchProjectDeadlineJob_AndIgnoreDistance_WhenIsRemote()
    {
        // Arrange
        var seekerId = "seeker-project-remote";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542, // Hanoi
            PreferredSalary: 50000m
        );

        // Job located in Ho Chi Minh City (10.7769, 106.7009), >1000km away, but isRemote = true
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 301,
            Title = "Thiết kế Banner và Landing Page Dự án",
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            CategoryId = 5,
            Category = new Category { Id = 5, Name = "Thiết kế đồ họa" },
            Salary = 60000m,
            Vacancies = 3,
            Deadline = DateTime.UtcNow.AddDays(14),
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(106.7009, 10.7769))
        });

        // Seeker has max distance of only 10km
        fakeSeekerRepo.Preferences = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            MaxDistanceKm = 10m,
            ExpectedSalaryMin = 50000m
        };

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(query);

        // Assert
        Assert.Single(result);
        var matched = result[0];
        Assert.Equal(301, matched.JobId);
        Assert.Equal(JobType.ProjectDeadline, matched.JobType);
        Assert.True(matched.IsRemote);
        Assert.Equal(0.0, matched.DistanceKm); // Distance ignored
        Assert.Equal(1.0, matched.Explanation?.DistanceScore); // Display indicator retained for Remote
        Assert.Equal(1.0, matched.Explanation?.ScheduleScore); // Display indicator retained for ProjectDeadline
        // Dynamic Weight Re-normalization: distance (Remote), schedule (ProjectDeadline), and category (not configured) excluded -> active = {salary=1.0} => 100.0%
        Assert.False(matched.Explanation!.IsCategoryApplicable);
        Assert.Equal(100.0, matched.MatchScore);
        Assert.Contains(matched.Explanation!.Highlights, h => h.Contains("Làm việc trực tuyến (Online)"));
    }

    [Fact]
    public async Task GetRecommendationsAsync_RemoteProjectMismatchCategory_ShouldNotOutrankMatchingOnsiteJob()
    {
        // Arrange
        var seekerId = "seeker-fair-ranking";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository();

        var query = new GetMatchingJobsQuery(
            JobSeekerId: seekerId,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 30000m
        );

        // Job 1: Onsite ~3km away, matching category, salary meets expectation, 100% free schedule
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 401,
            Title = "Phục vụ gần nhà",
            JobType = JobType.SpecificShift,
            IsRemote = false,
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" },
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0555)), // ~3km north
            JobTimeSlots =
            [
                new() { Id = 1, WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 }
            ]
        });

        // Job 2: Remote + ProjectDeadline, non-matching category, negotiable salary (0.70)
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 402,
            Title = "Dự án Remote khác ngành",
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            CategoryId = 9,
            Category = new Category { Id = 9, Name = "Khác" },
            Salary = 0m,
            SalaryType = SalaryType.Project,
            Vacancies = 1,
            Deadline = DateTime.UtcNow.AddDays(10),
            Status = JobStatus.Open,
            Location = GeoFactory.CreatePoint(new Coordinate(106.7009, 10.7769))
        });

        fakeSeekerRepo.Preferences = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            MaxDistanceKm = 10m,
            ExpectedSalaryMin = 30000m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m,
            WeightSchedule = 1.0m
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

        // Assert: Onsite matching job ranks well above Remote+Project non-matching job (35.0% without score inflation)
        Assert.Equal(2, result.Count);
        Assert.Equal(401, result[0].JobId);
        Assert.Equal(402, result[1].JobId);
        Assert.Equal(35.0, result[1].MatchScore);
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenSeekerHasNoLocation_ShouldNotFallbackToHoGuomAndShouldIncludeFarJobs()
    {
        // Arrange: Seeker has NO query coordinates and NO profile location (e.g. new student in HCMC or Hoa Lac)
        var seekerId = "seeker-no-loc";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository
        {
            Preferences = new JobSeekerPreference
            {
                JobSeekerId = seekerId,
                MaxDistanceKm = 10m,
                ExpectedSalaryMin = 25000m,
                WeightDistance = 2.0m,
                WeightSalary = 1.0m,
                WeightCategory = 1.0m,
                WeightSchedule = 1.0m
            }
        };

        // Job in Ho Chi Minh City (~1,150km from Ho Guom, Hanoi)
        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 501,
            Title = "Barista Quận 1",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" },
            Recruiter = new Recruiter { CompanyName = "Saigon Coffee" },
            Salary = 30000m,
            Status = JobStatus.Open,
            IsRemote = false,
            Location = GeoFactory.CreatePoint(new Coordinate(106.7009, 10.7769)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 }
            }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(new GetMatchingJobsQuery(JobSeekerId: seekerId));

        // Assert: Job is NOT wrongly filtered out by fake Ho Guom 10km radius, distance is re-normalized out, and missing location is flagged
        var item = Assert.Single(result);
        Assert.Equal(501, item.JobId);
        Assert.Equal(0.0, item.DistanceKm);
        Assert.NotNull(item.Explanation);
        Assert.False(item.Explanation!.IsDistanceApplicable);
        Assert.True(item.Explanation.IsSeekerLocationMissing);
        Assert.False(item.Explanation.IsCategoryApplicable);
        Assert.Equal(100.0, item.MatchScore);
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenSeekerHasNoPreferredCategories_ShouldNotPenalizeScore()
    {
        // Arrange: Seeker has location + salary expectation + free schedule, but did NOT select any preferred category
        var seekerId = "seeker-no-cat";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository
        {
            Preferences = new JobSeekerPreference
            {
                JobSeekerId = seekerId,
                MaxDistanceKm = 10m,
                ExpectedSalaryMin = 25000m,
                WeightDistance = 1.0m,
                WeightSalary = 1.0m,
                WeightCategory = 1.0m,
                WeightSchedule = 1.0m
            }
        };

        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 502,
            Title = "Gia sư Toán",
            CategoryId = 5,
            Category = new Category { Id = 5, Name = "Giáo dục" },
            Recruiter = new Recruiter { CompanyName = "EduCenter" },
            Salary = 35000m,
            Status = JobStatus.Open,
            IsRemote = false,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(20, 0, 0), Vacancies = 1 }
            }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(
            new GetMatchingJobsQuery(JobSeekerId: seekerId, Latitude: 21.0285, Longitude: 105.8542));

        // Assert: Re-normalized across {distance=1.0, salary=1.0, schedule=1.0} => 100.0% (NOT capped at 75.0%)
        var item = Assert.Single(result);
        Assert.Equal(502, item.JobId);
        Assert.NotNull(item.Explanation);
        Assert.False(item.Explanation!.IsCategoryApplicable);
        Assert.True(item.Explanation.IsDistanceApplicable);
        Assert.False(item.Explanation.IsSeekerLocationMissing);
        Assert.False(item.Explanation.IsScheduleApplicable);
        Assert.True(item.Explanation.IsSeekerScheduleMissing);
        Assert.Equal(100.0, item.MatchScore);
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenSeekerHasNotConfiguredSchedule_ShouldReNormalizeAndNotInflateWithFakeScheduleHighlight()
    {
        // Arrange: Seeker has location + salary expectation (30k) + job pays 15k (50%), NO weekly schedule & NO busy dates
        var seekerId = "seeker-no-sched";
        var fakeJobRepo = new FakeJobRepository();
        var fakeSeekerRepo = new FakeJobSeekerRepository
        {
            Preferences = new JobSeekerPreference
            {
                JobSeekerId = seekerId,
                MaxDistanceKm = 10m,
                ExpectedSalaryMin = 30000m,
                WeightDistance = 1.0m,
                WeightSalary = 1.0m,
                WeightCategory = 1.0m,
                WeightSchedule = 2.0m
            }
        };

        fakeJobRepo.Jobs.Add(new Job
        {
            Id = 503,
            Title = "Phục vụ bán thời gian",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Phục vụ" },
            Recruiter = new Recruiter { CompanyName = "Cafe B" },
            Salary = 15000m, // 50% of 30k expected
            Status = JobStatus.Open,
            IsRemote = false,
            Location = GeoFactory.CreatePoint(new Coordinate(105.8542, 21.0285)), // distance = 0km => 1.0
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(22, 0, 0), Vacancies = 2 }
            }
        });

        var coordinator = new MatchingCoordinator(fakeJobRepo, fakeSeekerRepo);

        // Act
        var result = await coordinator.GetRecommendationsAsync(
            new GetMatchingJobsQuery(JobSeekerId: seekerId, Latitude: 21.0285, Longitude: 105.8542));

        // Assert: W_schedule=0 & W_category=0 => only {distance=1.0, salary=(0.5)^4=0.0625} participate => (1.0 + 0.0625)/2 = 53.1%
        // (Previously inflated with fake "Khớp 100% lịch rảnh" when schedule was unconfigured)
        var item = Assert.Single(result);
        Assert.NotNull(item.Explanation);
        Assert.False(item.Explanation!.IsScheduleApplicable);
        Assert.True(item.Explanation.IsSeekerScheduleMissing);
        Assert.DoesNotContain(item.Explanation.Highlights, h => h.Contains("Khớp 100%"));
        Assert.Equal(53.1, item.MatchScore, precision: 1);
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
