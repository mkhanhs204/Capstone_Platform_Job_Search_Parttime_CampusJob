using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class OfferExpirationCandidateRepositoryTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 1, 0, 0, DateTimeKind.Utc); // 08:00 Vietnam.

    [Fact]
    public async Task ScanUsesStatusDeadlinesAndShiftStartBeforeKeysetPagingIncludingInvalidTermsForDiagnostics()
    {
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var rows = Enumerable.Range(1, 9).Select(Item).ToArray();
        rows[0].OfferExpiresAtUtc = Now; // Exact stored deadline.
        rows[1].OfferedAtUtc = Now.AddHours(-12); // Extended legacy deadline still scanned for diagnostic.
        rows[2].JobTimeSlot.WorkDate = new(2026, 11, 4); // Exact shift start.
        rows[3].JobTimeSlot.WorkDate = new(2026, 11, 4);
        rows[3].JobTimeSlot.StartTime += TimeSpan.FromTicks(1); // Not started yet.
        rows[4].OfferExpiresAtUtc = null;
        rows[5].OfferedAtUtc = null;
        rows[6].MoveToTestStatus(ApplicationStatus.Confirmed);
        rows[6].OfferExpiresAtUtc = Now;
        rows[7].JobTimeSlot.WorkDate = new(2026, 11, 3);
        // Row 9 is a valid, unexpired offer on a future shift.
        context.Applications.AddRange(rows);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new ApplicationRepository(context);
        var first = await repository.GetOfferExpirationCandidatesAsync(Now, 3);
        var second = await repository.GetOfferExpirationCandidatesAsync(Now, 3, first[^1].ApplicationId);
        Assert.Equal(new long[] { 1, 2, 3 }, first.Select(item => item.ApplicationId));
        Assert.Equal(new long[] { 5, 6, 8 }, second.Select(item => item.ApplicationId));
        Assert.Empty(await repository.GetOfferExpirationCandidatesAsync(Now, 3, 8));
        Assert.All(first, item => Assert.Equal("owner", item.JobSeekerId));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ScanTranslatesToBoundedMySqlProjectionWithoutLoadingGraphsOrOffset()
    {
        var capture = new ListFilteringRepositoryTests.CaptureCommand();
        await using var context = ListFilteringRepositoryTests.CreateContext(capture);
        await new ApplicationRepository(context).GetOfferExpirationCandidatesAsync(Now, 5, 101);
        Assert.Equal(1, capture.Executions);
        Assert.Contains("offer_expires_at", capture.Sql);
        Assert.Contains("offered_at", capture.Sql);
        Assert.Contains("work_date", capture.Sql);
        Assert.Contains("start_time", capture.Sql);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.DoesNotContain("OFFSET", capture.Sql);
        Assert.DoesNotContain("cv_snapshot_url", capture.Sql);
        Assert.Contains(101L, capture.Parameters);
        Assert.Contains(5, capture.Parameters);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(501, 0)]
    [InlineData(50, -1)]
    public async Task InvalidBoundsFailBeforeDatabaseAccess(int size, long after)
    {
        var capture = new ListFilteringRepositoryTests.CaptureCommand();
        await using var context = ListFilteringRepositoryTests.CreateContext(capture);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new ApplicationRepository(context).GetOfferExpirationCandidatesAsync(Now, size, after));
        Assert.Equal(0, capture.Executions);
    }

    private static JobApplication Item(int id)
    {
        var item = new JobApplication { Id = id, JobId = 1, JobSeekerId = "owner", JobTimeSlotId = id,
            OfferedAtUtc = Now.AddHours(-1), OfferExpiresAtUtc = Now.AddHours(10),
            JobTimeSlot = new JobTimeSlot { Id = id, JobId = 1, WorkDate = new(2026, 11, 5),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 } };
        item.MoveToTestStatus(ApplicationStatus.Offered);
        return item;
    }
}
