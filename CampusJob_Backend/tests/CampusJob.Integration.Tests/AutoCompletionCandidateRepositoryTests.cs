using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class AutoCompletionCandidateRepositoryTests
{
    private static readonly DateTime Cutoff = new(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ScanFiltersStatusAndVietnamBoundaryAndMalformedShiftsBeforePaging()
    {
        await using var context = Context();
        var items = Enumerable.Range(1, 13).Select(id => Item(id)).ToArray();
        items[0].JobTimeSlot.WorkDate = new(2026, 10, 31);
        items[2].JobTimeSlot.EndTime += TimeSpan.FromTicks(1);
        items[3].JobTimeSlot.WorkDate = new(2026, 11, 2);
        items[4] = Item(5, ApplicationStatus.Pending);
        items[5] = Item(6, ApplicationStatus.Completed);
        items[6].JobTimeSlot = null!;
        items[7].JobTimeSlot.WorkDate = DateOnly.MinValue;
        items[8].JobTimeSlot.StartTime = TimeSpan.FromTicks(-1);
        items[9].JobTimeSlot.EndTime = TimeSpan.FromDays(1);
        items[10].JobTimeSlot.StartTime = items[10].JobTimeSlot.EndTime;
        items[11].JobTimeSlot.StartTime = TimeSpan.FromHours(23);
        context.Applications.AddRange(items);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new ApplicationRepository(context);

        var first = await repository.GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, 2);
        var next = await repository.GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, 2, afterApplicationId: first[^1].Id);
        Assert.Equal(new long[] { 1, 2 }, first.Select(item => item.Id));
        Assert.Equal(13, Assert.Single(next).Id);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ScanTranslatesToBoundedMySqlDateTimeFilterWithoutOffsetOrTracking()
    {
        var capture = new ListFilteringRepositoryTests.CaptureCommand();
        await using var context = ListFilteringRepositoryTests.CreateContext(capture);
        await new ApplicationRepository(context).GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, 10, afterApplicationId: 100);
        Assert.Equal(1, capture.Executions);
        Assert.Contains("job_time_slots", capture.Sql);
        Assert.Contains("work_date", capture.Sql);
        Assert.Contains("end_time", capture.Sql);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.DoesNotContain("OFFSET", capture.Sql);
        Assert.Contains(100L, capture.Parameters);
        Assert.Contains(10, capture.Parameters);
        Assert.Contains(TimeSpan.FromDays(1), capture.Parameters);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(501, 0)]
    [InlineData(50, -1)]
    public async Task InvalidBatchOrCursorIsRejected(int size, long after)
    {
        await using var context = Context();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new ApplicationRepository(context)
            .GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, size, afterApplicationId: after));
    }

    [Fact]
    public async Task ScanIncludesEligibleRecurringShiftAndFiltersOutNonOverdueRecurringInBatch()
    {
        await using var context = Context();
        // Cutoff = 2026-11-01 08:00 UTC (2026-11-01 15:00+07), so nowUtc = 2026-11-04 08:00 UTC.
        // App 101: Recurring Mon/Wed (DaysOfWeek=[1,3]), 2026-10-26..2026-11-02 (EndDate is +1 day after cutoff,
        //   last occurrence is Wed 2026-10-28 08:00-12:00+07 -> ends 05:00 UTC <= Cutoff 08:00 UTC -> ELIGIBLE).
        // App 102: Recurring Mon/Fri (DaysOfWeek=[1,5]), 2026-10-26..2026-11-02 (last occurrence is Mon 2026-11-02 -> NOT ELIGIBLE).
        var eligibleRecurring = new JobApplication
        {
            Id = 101,
            JobId = 10,
            JobRecurringShiftId = 201,
            JobSeekerId = "seeker-1",
            JobRecurringShift = new JobRecurringShift
            {
                Id = 201,
                JobId = 10,
                DaysOfWeek = "[1,3]",
                StartDate = new DateOnly(2026, 10, 26),
                EndDate = new DateOnly(2026, 11, 1),
                StartTime = TimeSpan.FromHours(8),
                EndTime = TimeSpan.FromHours(12)
            }
        };
        eligibleRecurring.MoveToTestStatus(ApplicationStatus.Confirmed);

        var ineligibleRecurring = new JobApplication
        {
            Id = 102,
            JobId = 10,
            JobRecurringShiftId = 202,
            JobSeekerId = "seeker-2",
            JobRecurringShift = new JobRecurringShift
            {
                Id = 202,
                JobId = 10,
                DaysOfWeek = "[1,5]",
                StartDate = new DateOnly(2026, 10, 26),
                EndDate = new DateOnly(2026, 11, 2),
                StartTime = TimeSpan.FromHours(8),
                EndTime = TimeSpan.FromHours(12)
            }
        };
        ineligibleRecurring.MoveToTestStatus(ApplicationStatus.Confirmed);

        context.Applications.AddRange(ineligibleRecurring, eligibleRecurring);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var repository = new ApplicationRepository(context);
        var results = await repository.GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, batchSize: 10);

        Assert.Equal(new long[] { 101 }, results.Select(r => r.Id));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ScanIncludesEligibleProjectDeadlineAndFiltersOutFutureDeadlines()
    {
        await using var context = Context();
        var overdueProjectJob = new Job
        {
            Id = 501,
            RecruiterId = "rec-1",
            CategoryId = 1,
            Title = "Dự án quá hạn 72h",
            Description = "Mô tả",
            Address = "Online",
            Location = new NetTopologySuite.Geometries.Point(105.8, 21.0) { SRID = 4326 },
            Salary = 500000m,
            JobType = JobType.ProjectDeadline,
            Deadline = Cutoff
        };
        var futureProjectJob = new Job
        {
            Id = 502,
            RecruiterId = "rec-1",
            CategoryId = 1,
            Title = "Dự án chưa quá hạn",
            Description = "Mô tả",
            Address = "Online",
            Location = new NetTopologySuite.Geometries.Point(105.8, 21.0) { SRID = 4326 },
            Salary = 500000m,
            JobType = JobType.ProjectDeadline,
            Deadline = Cutoff.AddMinutes(1)
        };
        var eligibleApp = new JobApplication { Id = 201, JobId = 501, JobSeekerId = "seeker-1" };
        eligibleApp.MoveToTestStatus(ApplicationStatus.Confirmed);
        var ineligibleApp = new JobApplication { Id = 202, JobId = 502, JobSeekerId = "seeker-2" };
        ineligibleApp.MoveToTestStatus(ApplicationStatus.Confirmed);

        context.Jobs.AddRange(overdueProjectJob, futureProjectJob);
        context.Applications.AddRange(eligibleApp, ineligibleApp);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var repository = new ApplicationRepository(context);
        var results = await repository.GetConfirmedApplicationsOverdueForCompletionAsync(Cutoff, batchSize: 10);

        Assert.Equal(new long[] { 201 }, results.Select(r => r.Id));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    private static CampusJobDbContext Context() => new(new DbContextOptionsBuilder<CampusJobDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static JobApplication Item(int id, ApplicationStatus state = ApplicationStatus.Confirmed)
    {
        var item = new JobApplication
        {
            Id = id, JobId = 10, JobSeekerId = "seeker", JobTimeSlotId = id,
            JobTimeSlot = new JobTimeSlot
            {
                Id = id, JobId = 10, WorkDate = new(2026, 11, 1),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(15)
            }
        };
        item.MoveToTestStatus(state);
        return item;
    }
}
