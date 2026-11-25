using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Preferences;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;
using NetTopologySuite.Geometries;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests.Matching;

public class HighPriorityBackendFixesTests
{
    [Fact]
    public void H_BE_1_MatchingScoreCalculator_NullExpectedSalary_ReNormalizesWithoutFakeHighlightOrPenalty()
    {
        var calc = new MatchingScoreCalculator();
        var loc = new GeoLocation(21.0285, 105.8542);

        // Seeker sets ExpectedSalaryMin = null (no salary preference).
        // Low-pay job (18,000 VND/h) and high-pay job (35,000 VND/h) should NOT be penalized against a hidden 25k default
        // and must NOT emit fake "+10.000đ/h" highlights.
        var lowPay = calc.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 18000m,
            expectedSalaryMin: null,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0);

        var highPay = calc.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 35000m,
            expectedSalaryMin: null,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0);

        Assert.Equal(1.0, lowPay.TotalScore);
        Assert.Equal(1.0, highPay.TotalScore);
        Assert.DoesNotContain(highPay.Highlights, h => h.Contains("mong muốn") || h.Contains("kỳ vọng"));
    }

    [Fact]
    public void H_BE_3_PreferenceRules_RejectsValuesThatRoundToZeroAtTwoDecimals()
    {
        // Distance 0.004 rounds to 0.00 -> must throw ValidationException
        var badDist = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 25000m,
            MaxDistanceKm = 0.004m,
            WeightDistance = 1m,
            WeightSalary = 1m,
            WeightCategory = 1m,
            WeightSchedule = 1m,
            PreferredCategoryIds = [1]
        };
        Assert.Throws<ValidationException>(() => JobSeekerPreferenceRules.ValidateUpdatePreferences(badDist));

        // Salary 0.004 rounds to 0.00 -> must throw ValidationException
        var badSalary = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 0.004m,
            MaxDistanceKm = 10m,
            WeightDistance = 1m,
            WeightSalary = 1m,
            WeightCategory = 1m,
            WeightSchedule = 1m,
            PreferredCategoryIds = [1]
        };
        Assert.Throws<ValidationException>(() => JobSeekerPreferenceRules.ValidateUpdatePreferences(badSalary));

        // All weights 0.001 round to 0.00 -> total rounded weight = 0 -> must throw ValidationException
        var badWeights = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 25000m,
            MaxDistanceKm = 10m,
            WeightDistance = 0.001m,
            WeightSalary = 0.001m,
            WeightCategory = 0.001m,
            WeightSchedule = 0.001m,
            PreferredCategoryIds = [1]
        };
        Assert.Throws<ValidationException>(() => JobSeekerPreferenceRules.ValidateUpdatePreferences(badWeights));
    }

    [Fact]
    public async Task H_BE_4_OnsiteJobWithZeroZeroCoordinates_ReNormalizesDistanceWeightInsteadOfZeroScore()
    {
        var job = new Job
        {
            Id = 501,
            Title = "Nhân viên kho",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "Kho vận" },
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            Location = new Point(0, 0) { SRID = 4326 },
            JobTimeSlots =
            [
                new JobTimeSlot
                {
                    Id = 1,
                    JobId = 501,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2
                }
            ]
        };

        var coordinator = new MatchingCoordinator(
            new FakeJobRepo([job]),
            new FakeSeekerRepo(new JobSeekerPreference
            {
                JobSeekerId = "js-zero-coord",
                ExpectedSalaryMin = 30000m,
                MaxDistanceKm = 10m,
                WeightDistance = 2m,
                WeightSalary = 1m,
                WeightCategory = 1m,
                WeightSchedule = 1m
            }, [1]));

        var results = await coordinator.GetRecommendationsAsync(new GetMatchingJobsQuery(
            JobSeekerId: "js-zero-coord",
            Latitude: 21.0285,
            Longitude: 105.8542,
            Limit: 10));

        var matched = Assert.Single(results);
        Assert.Equal(0.0, matched.DistanceKm);
        // Previously DistanceScore was 0.0 (~11,500 km to (0,0)), dragging MatchScore down to 60%!
        Assert.Equal(100.0, matched.MatchScore);
        Assert.DoesNotContain(matched.Explanation.Highlights, h => h.Contains("Gần bạn (0.0 km)"));
    }

    [Fact]
    public async Task H_BE_5_ExcludesAppliedProjectJobs_AndPreservesDailySalaryNormalizationBeforeSlotFiltering()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));

        // ProjectDeadline job already applied by seeker -> must be excluded
        var appliedProject = new Job
        {
            Id = 601,
            Title = "Thiết kế poster đã ứng tuyển",
            CategoryId = 1,
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            Salary = 500000m,
            SalaryType = SalaryType.Project,
            Vacancies = 3,
            Deadline = DateTime.UtcNow.AddDays(5),
            Status = JobStatus.Open
        };

        // Daily-salary job with TWO 4-hour shifts on the same day (8h/day -> 240,000 / 8 = 30,000 VND/h).
        // Shift 1 is already FULL (vacancies = 1, 1 confirmed app).
        // Previously mutating job.JobTimeSlots removed Shift 1 before SalaryNormalizer, inflating rate to 240,000 / 4 = 60,000 VND/h!
        var confirmedApp = new JobApplication { Id = 9001, JobId = 602, JobTimeSlotId = 10 };
        confirmedApp.MoveToTestStatus(ApplicationStatus.Confirmed);
        var slotFull = new JobTimeSlot
        {
            Id = 10,
            JobId = 602,
            WorkDate = tomorrow,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 1,
            Applications = [confirmedApp]
        };
        var slotOpen = new JobTimeSlot
        {
            Id = 11,
            JobId = 602,
            WorkDate = tomorrow,
            StartTime = new TimeSpan(13, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            Vacancies = 2
        };
        var dailyJob = new Job
        {
            Id = 602,
            Title = "Phục vụ sự kiện theo ngày",
            CategoryId = 1,
            JobType = JobType.SpecificShift,
            IsRemote = true,
            Salary = 240000m,
            SalaryType = SalaryType.Daily,
            Status = JobStatus.Open,
            JobTimeSlots = [slotFull, slotOpen],
            Applications = [confirmedApp]
        };

        var pendingProjectApp = new JobApplication
        {
            Id = 7001,
            JobId = 601,
            JobSeekerId = "js-hbe5",
            JobTimeSlotId = null,
            JobRecurringShiftId = null
        };
        pendingProjectApp.MoveToTestStatus(ApplicationStatus.Pending);
        var appRepo = new FakeApplicationRepo([pendingProjectApp]);

        var coordinator = new MatchingCoordinator(
            new FakeJobRepo([appliedProject, dailyJob]),
            new FakeSeekerRepo(new JobSeekerPreference
            {
                JobSeekerId = "js-hbe5",
                ExpectedSalaryMin = 30000m,
                MaxDistanceKm = 10m,
                WeightDistance = 1m,
                WeightSalary = 1m,
                WeightCategory = 1m,
                WeightSchedule = 1m
            }, [1]),
            appRepo);

        var results = await coordinator.GetRecommendationsAsync(new GetMatchingJobsQuery(
            JobSeekerId: "js-hbe5",
            Limit: 10));

        // Applied project job 601 must be excluded; only dailyJob 602 remains
        var matched = Assert.Single(results);
        Assert.Equal(602, matched.JobId);
        // Must remain 30,000 VND/h (240k / 8h total), NOT inflated to 60,000 VND/h, and original JobTimeSlots must NOT be mutated
        Assert.Equal(30000m, matched.SalaryPerHour);
        Assert.Equal(2, dailyJob.JobTimeSlots.Count);
        Assert.Equal(1, matched.AvailableShiftsCount);
    }

    [Fact]
    public async Task H_BE_6_UpdateJobCriteriaHandler_ConcurrentApplicationDuringAiModeration_ThrowsAndRollsBack()
    {
        var job = new Job
        {
            Id = 701,
            RecruiterId = "rec-1",
            CategoryId = 1,
            Title = "Thu ngân part-time",
            Description = "Hỗ trợ bán hàng",
            Address = "Hà Nội",
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            JobCandidateCriteria =
            [
                new JobCandidateCriterion { Id = 1, JobId = 701, CriterionName = "Giao tiếp", CriterionValue = "Tốt", IsRequired = true }
            ]
        };

        // Simulates an application arriving AFTER initial load / during AI moderation call
        var jobRepo = new FakeJobRepo([job], hasConcurrentApplicationOnLock: true);
        var uow = new FakeUow();
        var analyzeHandler = new AnalyzeJobHandler(new JobAiClientStub(), new());

        var handler = new UpdateJobCriteriaHandler(
            new FakeCurrentUser("rec-1"),
            jobRepo,
            uow,
            new UpdateJobCriteriaValidator(),
            analyzeHandler);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new UpdateJobCriteriaCommand
        {
            JobId = 701,
            Criteria = [new JobCriterionInputDto { CriterionName = "Tiếng Anh", CriterionValue = "IELTS 6.0", IsRequired = true }]
        }));

        Assert.Equal(ErrorCode.AppliedJobCriteriaCannotBeModified, ex.ErrorCode);
        Assert.True(uow.RolledBack);
        Assert.False(uow.Committed);
        // Original criterion must remain untouched!
        var preserved = Assert.Single(job.JobCandidateCriteria);
        Assert.Equal("Giao tiếp", preserved.CriterionName);
    }

    private sealed class FakeCurrentUser(string userId) : ICurrentUser
    {
        public string? UserId => userId;
        public string? Email => $"{userId}@test.local";
        public string? Role => "RECRUITER";
        public bool IsAuthenticated => true;
    }

    private sealed class FakeUow : IUnitOfWork
    {
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) { Committed = true; return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { RolledBack = true; return Task.CompletedTask; }
    }

    private sealed class FakeJobRepo(IReadOnlyList<Job> jobs, bool hasConcurrentApplicationOnLock = false) : IJobRepository
    {
        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(jobs.FirstOrDefault(j => j.Id == id));
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(jobs.FirstOrDefault(j => j.Id == id));
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(jobs);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Job>>(jobs.Where(j => j.RecruiterId == recruiterId).ToList());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasApplicationsForJobForUpdateAsync(long jobId, CancellationToken cancellationToken = default)
            => Task.FromResult(hasConcurrentApplicationOnLock);
    }

    private sealed class FakeSeekerRepo(JobSeekerPreference pref, int[] catIds) : IJobSeekerRepository
    {
        public Task<bool> ExistsAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<JobSeeker?> GetProfileWorkspaceAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<JobSeeker?> GetForUpdateAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerPreference?>(pref);
        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(catIds.Select(c => new JobSeekerPreferredCategory { JobSeekerId = jobSeekerId, CategoryId = c }).ToList());
        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TimeSlot>>([]);
        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>([]);
        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>([]);
        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) => Task.FromResult(new TimeSlot { StartTime = startTime, EndTime = endTime });
        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerSpecificBusyDate?>(null);
        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }

    private sealed class FakeApplicationRepo(IReadOnlyList<JobApplication> apps) : IApplicationRepository
    {
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string jobSeekerId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<JobApplication>>(apps.Where(a => a.JobSeekerId == jobSeekerId).ToList());
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<JobApplication?>(null);
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobApplication>>([]);
        public Task AddAsync(JobApplication application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(JobApplication application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, (double?, int, int, int)>>(new Dictionary<string, (double?, int, int, int)>());
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => Task.FromResult<JobApplication?>(null);
    }
}
