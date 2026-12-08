using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusJob.Integration.Tests;

public class ScheduleAndPreferencesPersistenceTests
{
    private static CampusJobDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase($"campusjob_sched_pref_{Guid.NewGuid():N}")
            .Options;
        return new CampusJobDbContext(options);
    }

    [Fact]
    public async Task UpsertPreferencesAsync_RetainingExistingCategories_DoesNotThrowCompositeKeyTrackingException()
    {
        await using var db = CreateInMemoryContext();
        var repo = new JobSeekerRepository(db);
        const string seekerId = "seeker-pref-1";

        var initial = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            ExpectedSalaryMin = 25000m,
            MaxDistanceKm = 10,
            WeightDistance = 1m,
            WeightSalary = 1m,
            WeightCategory = 1m,
            WeightSchedule = 1m,
            HighMatchAlertEnabled = false,
            HighMatchAlertThreshold = 80
        };

        await repo.UpsertPreferencesAsync(initial, [1, 2]);
        await db.SaveChangesAsync();

        // Update preferences while KEEPING category 2 and replacing 1 -> 3 (previously threw InvalidOperationException)
        var updated = new JobSeekerPreference
        {
            JobSeekerId = seekerId,
            ExpectedSalaryMin = 30000m,
            MaxDistanceKm = 15,
            WeightDistance = 2m,
            WeightSalary = 1.5m,
            WeightCategory = 1m,
            WeightSchedule = 2.5m,
            HighMatchAlertEnabled = true,
            HighMatchAlertThreshold = 85
        };

        await repo.UpsertPreferencesAsync(updated, [2, 3]);
        await db.SaveChangesAsync();

        var persistedIds = await db.JobSeekerPreferredCategories
            .Where(x => x.JobSeekerId == seekerId)
            .Select(x => x.CategoryId)
            .OrderBy(id => id)
            .ToListAsync();

        Assert.Equal([2, 3], persistedIds);

        var persistedPref = await db.JobSeekerPreferences.SingleAsync(x => x.JobSeekerId == seekerId);
        Assert.Equal(30000m, persistedPref.ExpectedSalaryMin);
        Assert.True(persistedPref.HighMatchAlertEnabled);
        Assert.Equal(85, persistedPref.HighMatchAlertThreshold);
    }

    [Fact]
    public async Task ReplaceWeeklyScheduleAsync_RetainingExistingBusySlots_DoesNotThrowAndClearsOmittedDays()
    {
        await using var db = CreateInMemoryContext();
        var repo = new JobSeekerRepository(db);
        const string seekerId = "seeker-sched-1";

        await repo.ReplaceWeeklyScheduleAsync(
            seekerId,
            new Dictionary<ScheduleDay, IReadOnlyList<long>>
            {
                [ScheduleDay.Monday] = [1, 2, 3],
                [ScheduleDay.Tuesday] = [4, 5]
            });
        await db.SaveChangesAsync();

        // Update Monday while KEEPING slots 2 & 3 and adding slot 4 (previously threw InvalidOperationException)
        // Also omit Tuesday so its stale busy slots are cleared cleanly.
        await repo.ReplaceWeeklyScheduleAsync(
            seekerId,
            new Dictionary<ScheduleDay, IReadOnlyList<long>>
            {
                [ScheduleDay.Monday] = [2, 3, 4]
            });
        await db.SaveChangesAsync();

        var mondaySlots = await db.JobSeekerSchedules
            .Include(s => s.JobSeekerBusySlots)
            .Where(s => s.JobSeekerId == seekerId && s.DayOfWeek == ScheduleDay.Monday)
            .SelectMany(s => s.JobSeekerBusySlots.Select(bs => bs.TimeSlotId))
            .OrderBy(id => id)
            .ToListAsync();

        var tuesdaySlots = await db.JobSeekerSchedules
            .Include(s => s.JobSeekerBusySlots)
            .Where(s => s.JobSeekerId == seekerId && s.DayOfWeek == ScheduleDay.Tuesday)
            .SelectMany(s => s.JobSeekerBusySlots.Select(bs => bs.TimeSlotId))
            .ToListAsync();

        Assert.Equal([2L, 3L, 4L], mondaySlots);
        Assert.Empty(tuesdaySlots);

        // Lưu lịch trống toàn tuần (bật nhận việc cả tuần) vẫn phải tạo bản ghi JobSeekerSchedule để phân biệt với user chưa từng cấu hình
        const string allWeekSeekerId = "seeker-all-week";
        await repo.ReplaceWeeklyScheduleAsync(allWeekSeekerId, new Dictionary<ScheduleDay, IReadOnlyList<long>>());
        await db.SaveChangesAsync();

        var allWeekSchedules = await db.JobSeekerSchedules
            .Include(s => s.JobSeekerBusySlots)
            .Where(s => s.JobSeekerId == allWeekSeekerId)
            .ToListAsync();
        Assert.Equal(7, allWeekSchedules.Count);
        Assert.All(allWeekSchedules, s => Assert.Empty(s.JobSeekerBusySlots));
    }

    [Theory]
    [InlineData(10, 95.0, 105.0, null)]
    [InlineData(10, 21.0, 185.0, null)]
    [InlineData(10, 21.0, null, null)]
    [InlineData(0, null, null, null)]
    [InlineData(101, null, null, null)]
    [InlineData(10, null, null, 120.0)]
    public async Task H_BE_2_GetMyMatchingJobs_InvalidQueryParams_ReturnsBadRequestWithoutCallingHandler(
        int limit,
        double? lat,
        double? lng,
        double? minScore)
    {
        var controller = new JobSeekerPreferencesController(null!, null!);
        var handler = new GetMatchingJobsHandler(new StubMatchingCoordinator(), new StubCurrentUser());

        var response = await controller.GetMyMatchingJobs(handler, limit: limit, lat: lat, lng: lng, minScore: minScore);

        Assert.IsType<BadRequestObjectResult>(response.Result);
    }

    [Fact]
    public async Task M_BE_5_GetCandidatesForJob_AiScreeningPending_ExcludesJobsWithZeroCriteria()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase($"ai_screening_pending_filter_{Guid.NewGuid():N}")
            .Options;

        await using var db = new CampusJobDbContext(options);
        var user = new User { Id = "seeker-ai-1", Username = "seeker_ai_1", Email = "seeker_ai_1@test.local", PasswordHash = "h", FullName = "Nguyen A" };
        var seeker = new JobSeeker { Id = user.Id, User = user, Location = new NetTopologySuite.Geometries.Point(105.85, 21.02) { SRID = 4326 } };
        var recUser = new User { Id = "rec-ai-1", Username = "rec_ai_1", Email = "rec_ai_1@test.local", PasswordHash = "h", FullName = "Rec A" };
        var recruiter = new Recruiter { Id = recUser.Id, User = recUser, CompanyName = "Co A", Location = new NetTopologySuite.Geometries.Point(105.85, 21.02) { SRID = 4326 } };
        var cat = new Category { Id = 1, Name = "IT" };
        var jobWithoutCriteria = new Job
        {
            Id = 5001,
            RecruiterId = recruiter.Id,
            Recruiter = recruiter,
            CategoryId = cat.Id,
            Category = cat,
            Title = "No Criteria Job",
            Salary = 30000m,
            Address = "Hanoi",
            Location = new NetTopologySuite.Geometries.Point(105.85, 21.02) { SRID = 4326 },
            Status = JobStatus.Open
        };
        var appWithoutCriteria = new CampusJob.Domain.Entities.Application
        {
            Id = 6001,
            JobId = jobWithoutCriteria.Id,
            Job = jobWithoutCriteria,
            JobSeekerId = seeker.Id,
            JobSeeker = seeker
        };

        db.Users.AddRange(user, recUser);
        db.JobSeekers.Add(seeker);
        db.Recruiters.Add(recruiter);
        db.Categories.Add(cat);
        db.Jobs.Add(jobWithoutCriteria);
        db.Applications.Add(appWithoutCriteria);
        await db.SaveChangesAsync();

        var repo = new ApplicationRepository(db);
        var (items, totalCount) = await repo.GetJobCandidatesPagedAsync(
            jobId: 5001,
            jobTimeSlotId: null,
            status: null,
            keyword: null,
            matchedCriterionIds: null,
            matchAllCriteria: false,
            aiScreeningStatus: AiScreeningTaskStatus.Pending,
            pageNumber: 1,
            pageSize: 20,
            cancellationToken: default,
            jobRecurringShiftId: null,
            requiredCriterionIds: null);

        Assert.Equal(0, totalCount);
        Assert.Empty(items);
    }

    private sealed class StubCurrentUser : ICurrentUser
    {
        public string? UserId => "seeker-1";
        public string? Email => "seeker-1@test.local";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated => true;
    }

    private sealed class StubMatchingCoordinator : IMatchingCoordinator
    {
        public Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(GetMatchingJobsQuery query, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Handler must not be called for invalid query parameters.");
    }
}
