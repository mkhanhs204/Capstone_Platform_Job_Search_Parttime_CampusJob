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
