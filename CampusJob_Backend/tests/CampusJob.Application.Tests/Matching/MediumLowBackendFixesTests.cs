using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobCriteria;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Schedules;
using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;
using NetTopologySuite.Geometries;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests.Matching;

public class MediumLowBackendFixesTests
{
    [Fact]
    public void M_BE_1_NullElementsInWeeklyScheduleAndCriteria_ThrowValidationExceptionNotNullReference()
    {
        var scheduleCmd = new UpdateWeeklyScheduleCommand
        {
            Days = [null!]
        };
        var scheduleEx = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(scheduleCmd));
        Assert.True(scheduleEx.Errors.ContainsKey("Days[0]"));

        var criteriaErrors = new Dictionary<string, string[]>();
        JobCriteriaValidationRules.ValidateCriteria<JobCriterionInputDto>([null!], criteriaErrors);
        Assert.True(criteriaErrors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public async Task M_BE_2_MatchingCoordinator_SerializesDeadlineWithUtcDateTimeKind()
    {
        var unspecifiedDeadline = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(5), DateTimeKind.Unspecified);
        var projectJob = new Job
        {
            Id = 801,
            Title = "UTC Deadline Project",
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            Status = JobStatus.Open,
            Vacancies = 2,
            Deadline = unspecifiedDeadline,
            Salary = 1_500_000m,
            SalaryType = SalaryType.Project,
            Location = new Point(0, 0) { SRID = 4326 },
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "IT" },
            Recruiter = new Recruiter { CompanyName = "CampusLab" }
        };

        var coordinator = new MatchingCoordinator(
            new FakeJobRepo([projectJob]),
            new FakeSeekerRepo(null),
            new FakeAppRepo([]));

        var results = await coordinator.GetRecommendationsAsync(
            new GetMatchingJobsQuery(JobSeekerId: "seeker-utc", Latitude: 21.0285, Longitude: 105.8542, Limit: 10));

        var dto = Assert.Single(results);
        Assert.NotNull(dto.Deadline);
        Assert.Equal(DateTimeKind.Utc, dto.Deadline!.Value.Kind);
    }

    [Fact]
    public void M_BE_3_JobSearchSchedule_HandlesEndTimeOnlyAndOvernightSearchWindowCorrectly()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(2));
        var overnightJob = new Job
        {
            Id = 802,
            JobType = JobType.SpecificShift,
            Status = JobStatus.Open,
            JobTimeSlots =
            [
                new JobTimeSlot { Id = 1, WorkDate = tomorrow, StartTime = new TimeSpan(22, 0, 0), EndTime = new TimeSpan(6, 0, 0), Vacancies = 2 }
            ]
        };
        var earlyMorningJob = new Job
        {
            Id = 803,
            JobType = JobType.SpecificShift,
            Status = JobStatus.Open,
            JobTimeSlots =
            [
                new JobTimeSlot { Id = 2, WorkDate = tomorrow, StartTime = new TimeSpan(1, 0, 0), EndTime = new TimeSpan(5, 0, 0), Vacancies = 2 }
            ]
        };

        // EndTime-only (12:00) must NOT match overnight 22:00-06:00
        var endOnlyCriteria = new JobSearchCriteriaDto { EndTime = new TimeSpan(12, 0, 0) };
        Assert.False(JobSearchSchedule.Matches(overnightJob, endOnlyCriteria));
        Assert.True(JobSearchSchedule.Matches(earlyMorningJob, endOnlyCriteria));

        // Overnight window (21:00 -> 07:00) must match BOTH 22:00-06:00 and early-morning 01:00-05:00
        var overnightWindow = new JobSearchCriteriaDto { StartTime = new TimeSpan(21, 0, 0), EndTime = new TimeSpan(7, 0, 0) };
        Assert.True(JobSearchSchedule.Matches(overnightJob, overnightWindow));
        Assert.True(JobSearchSchedule.Matches(earlyMorningJob, overnightWindow));
    }

    [Fact]
    public async Task M_BE_6_ExpiredOpenJob_IsLockedInGetJobCriteriaAndRejectedInUpdateJobCriteria()
    {
        var expiredOpenJob = new Job
        {
            Id = 804,
            RecruiterId = "rec-1",
            Title = "Expired Open Job",
            Status = JobStatus.Open,
            ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5),
            Applications = [],
            JobCandidateCriteria = []
        };

        var dto = GetJobCriteriaHandler.MapToDto(expiredOpenJob);
        Assert.True(dto.IsLocked);
        Assert.NotNull(dto.LockReason);

        var handler = new UpdateJobCriteriaHandler(
            new FakeCurrentUser("rec-1", "RECRUITER"),
            new FakeJobRepo([expiredOpenJob]),
            new FakeUnitOfWork(),
            new UpdateJobCriteriaValidator(),
            new AnalyzeJobHandler(new JobAiClientStub(), new()));

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new UpdateJobCriteriaCommand
        {
            JobId = 804,
            Criteria = [new JobCriterionInputDto { CriterionName = "Giao tiếp", CriterionValue = "Tốt", IsRequired = true }]
        }));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
    }

    [Fact]
    public void L_BE_1_ScheduleRules_RejectsNumericDayAndNonStrictTimesAndAllows2400EndTime()
    {
        var today = new DateOnly(2026, 11, 24);

        // Numeric ScheduleDay "0" must be rejected
        Assert.Throws<ValidationException>(() => JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(
            new UpdateWeeklyScheduleCommand { Days = [new WeeklyDayBusySlotsInput { DayOfWeek = "0", TimeSlotIds = [1] }] }));

        // Non-zero seconds or AM/PM must be rejected
        Assert.Throws<ValidationException>(() => JobSeekerScheduleRules.ValidateAddSpecificBusyDate(
            new AddSpecificBusyDateCommand { BusyDate = today, StartTime = "08:30:59", EndTime = "10:00" }, today));
        Assert.Throws<ValidationException>(() => JobSeekerScheduleRules.ValidateAddSpecificBusyDate(
            new AddSpecificBusyDateCommand { BusyDate = today, StartTime = "8:30 AM", EndTime = "10:00" }, today));

        // 23:59 is accepted as full-day end time, while 24:00 stays rejected per SDD 00:00..23:59 contract
        var (_, end2359) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(
            new AddSpecificBusyDateCommand { BusyDate = today, StartTime = "00:00", EndTime = "23:59" }, today);
        Assert.Equal(new TimeSpan(23, 59, 0), end2359);

        Assert.Throws<ValidationException>(() => JobSeekerScheduleRules.ValidateAddSpecificBusyDate(
            new AddSpecificBusyDateCommand { BusyDate = today, StartTime = "22:00", EndTime = "24:00" }, today));
    }

    [Fact]
    public async Task L_BE_2_AddSpecificBusyDate_RejectsOverlappingRangesOnSameDate()
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(2));
        var existing = new JobSeekerSpecificBusyDate
        {
            Id = 1,
            JobSeekerId = "seeker-1",
            BusyDate = targetDate,
            TimeSlotId = 10,
            TimeSlot = new TimeSlot { Id = 10, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(10, 0, 0) }
        };

        var handler = new AddSpecificBusyDateHandler(
            new FakeCurrentUser("seeker-1", "JOBSEEKER"),
            new FakeSeekerRepo(null, [existing]),
            new FakeUnitOfWork());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new AddSpecificBusyDateCommand
        {
            BusyDate = targetDate,
            StartTime = "09:00",
            EndTime = "11:00"
        }));
        Assert.Equal(ErrorCode.SpecificBusyDateAlreadyExists, ex.ErrorCode);
    }

    [Fact]
    public async Task L_BE_3_ReEvaluateApplicationAsync_SkipsObsoleteStatusAndActiveLease()
    {
        var activeLeaseApp = new JobApplication
        {
            Id = 901,
            JobId = 1,
            JobSeekerId = "seeker-1",
            Job = new Job { Id = 1, JobCandidateCriteria = [new JobCandidateCriterion { Id = 1, CriterionName = "A", CriterionValue = "B" }] },
            AiScreeningTask = new AiScreeningTask
            {
                ApplicationId = 901,
                Status = AiScreeningTaskStatus.Processing,
                LockedUntil = DateTime.UtcNow.AddMinutes(5)
            }
        };
        var withdrawnApp = new JobApplication
        {
            Id = 902,
            JobId = 1,
            JobSeekerId = "seeker-1",
            Job = new Job { Id = 1, JobCandidateCriteria = [new JobCandidateCriterion { Id = 1, CriterionName = "A", CriterionValue = "B" }] }
        };
        withdrawnApp.MoveToTestStatus(ApplicationStatus.Withdrawn);

        var evalClient = new ThrowingEvalClient();
        var handler = new ProcessAiScreeningTasksHandler(
            new FakeAppRepo([activeLeaseApp, withdrawnApp]),
            new CandidateEvaluationInputBuilder(null!, null!),
            evalClient,
            new FakeUnitOfWork(),
            new CandidateCriterionScorer([new GeneralCriterionScoringStrategy()]),
            new CandidateScoringSettingsRepositoryStub());

        var leaseRes = await handler.ReEvaluateApplicationAsync(901);
        var obsoleteRes = await handler.ReEvaluateApplicationAsync(902);

        Assert.True(leaseRes.IsSuccess);
        Assert.False(leaseRes.Value);
        Assert.True(obsoleteRes.IsSuccess);
        Assert.False(obsoleteRes.Value);
    }

    [Fact]
    public void L_BE_4_ScheduleConflictChecker_DetectsOvernightCrossMidnightConflict()
    {
        var checker = new ScheduleConflictChecker();
        var friday = new DateOnly(2026, 11, 27);
        var saturday = friday.AddDays(1);

        var fridayOvernight = new TimeRange(new TimeSpan(22, 0, 0), new TimeSpan(6, 0, 0));
        var saturdayEarly = new TimeRange(new TimeSpan(2, 0, 0), new TimeSpan(5, 0, 0));
        var saturdayMorning = new TimeRange(new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0));

        Assert.True(checker.HasConflict(friday, fridayOvernight, saturday, saturdayEarly));
        Assert.False(checker.HasConflict(friday, fridayOvernight, saturday, saturdayMorning));
    }

    private sealed class FakeCurrentUser(string id, string role) : ICurrentUser
    {
        public string? UserId => id;
        public string? Email => $"{id}@test.local";
        public string? Role => role;
        public bool IsAuthenticated => true;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ThrowingEvalClient : ICandidateEvaluationClient
    {
        public Task<IReadOnlyList<CandidateCriterionEvaluation>> EvaluateAsync(CandidateEvaluationInput input, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("AI evaluation must not run for obsolete or leased tasks.");
    }

    private sealed class FakeJobRepo(IReadOnlyList<Job> jobs) : IJobRepository
    {
        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(jobs.FirstOrDefault(j => j.Id == id));
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(jobs.FirstOrDefault(j => j.Id == id));
        public Task<bool> HasApplicationsForJobForUpdateAsync(long jobId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult(jobs);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult(jobs);
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSeekerRepo(JobSeekerPreference? pref, IReadOnlyList<JobSeekerSpecificBusyDate>? busyDates = null) : IJobSeekerRepository
    {
        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(pref);
        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>([]);
        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>([]);
        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(busyDates ?? []);
        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) => Task.FromResult(new TimeSlot { Id = 99, StartTime = startTime, EndTime = endTime });
        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeeker?>(null);
        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TimeSlot>>([]);
        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerSpecificBusyDate?>(null);
        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }

    private sealed class FakeAppRepo(IReadOnlyList<JobApplication> apps) : IApplicationRepository
    {
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string jobSeekerId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<JobApplication>>(apps.Where(a => a.JobSeekerId == jobSeekerId).ToList());
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(apps.FirstOrDefault(a => a.Id == id));
        public Task<JobApplication?> GetApplicationForAiScreeningAsync(long applicationId, CancellationToken cancellationToken = default)
            => Task.FromResult(apps.FirstOrDefault(a => a.Id == applicationId));
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<JobApplication>>([]);
        public Task AddAsync(JobApplication application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(JobApplication application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, (double?, int, int, int)>>(new Dictionary<string, (double?, int, int, int)>());
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
            => Task.FromResult(apps.FirstOrDefault(a => a.Id == applicationId));
    }
}
