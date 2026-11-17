using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Analytics.Commands.RebuildDailyAnalytics;
using CampusJob.Application.Features.Analytics.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public sealed class HybridAnalyticsTests
{
    private static readonly DateTime Now = new(2026, 10, 22, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Yesterday = new(2026, 10, 21);
    private static readonly DateOnly Today = new(2026, 10, 22);

    [Theory]
    [InlineData(21, 21, 2, 1)]
    [InlineData(22, 22, 2, 1)]
    [InlineData(21, 22, 4, 2)]
    public async Task Overview_MatchesDirectCountsAcrossVietnamMidnight(int fromDay, int toDay, long jobs, long reports)
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        await Rebuilder(context).HandleAsync(Yesterday);
        var from = new DateOnly(2026, 10, fromDay);
        var to = new DateOnly(2026, 10, toDay);
        var overview = await Aggregator(context).GetOverviewAsync(from, to);
        var direct = await new AnalyticsRepository(context).CalculateAsync(VietnamAnalyticsCalendar.StartUtc(from),
            to == Today ? Now : VietnamAnalyticsCalendar.StartUtc(to.AddDays(1)));

        Assert.Equal(jobs, overview.JobsCreated);
        Assert.Equal(reports, overview.ReportsCreated);
        Assert.Equal(direct.JobsCreated, overview.JobsCreated);
        Assert.Equal(direct.ReportsCreated, overview.ReportsCreated);
    }

    [Fact]
    public async Task Overview_UsesStoredHistoryAndFetchesTodayOnEveryRequest()
    {
        await using var context = CreateContext();
        context.DailyAnalyticsSnapshots.AddRange(
            new DailyAnalyticsSnapshot { StatsDate = Yesterday, JobsCreated = 1200, ReportsCreated = 80 },
            new DailyAnalyticsSnapshot { StatsDate = Today, JobsCreated = 9999, ReportsCreated = 9999 });
        await context.SaveChangesAsync();
        var first = await Aggregator(context).GetOverviewAsync(Yesterday, Today);
        Assert.Equal(1200, first.JobsCreated);
        Assert.Equal(80, first.ReportsCreated);

        context.Jobs.Add(new Job { Id = 10, Salary = 30000m, CreatedAtUtc = Now.AddMinutes(-1) });
        await context.SaveChangesAsync();
        var second = await Aggregator(context).GetOverviewAsync(Yesterday, Today);
        Assert.Equal(1201, second.JobsCreated);
        Assert.Equal(80, second.ReportsCreated);
        Assert.Single(await context.DailyAnalyticsSnapshots.ToListAsync());
    }

    [Fact]
    public async Task MissingSnapshots_AreCalculatedWithoutWritingOnRead()
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        var overview = await Aggregator(context).GetOverviewAsync(Yesterday.AddDays(-2), Today);
        Assert.Equal(5, overview.JobsCreated); // Includes the record just before yesterday's midnight.
        Assert.Equal(2, overview.ReportsCreated);
        Assert.Empty(await context.DailyAnalyticsSnapshots.ToListAsync());
    }

    [Fact]
    public async Task Rebuild_IsIdempotentAndPersistsZeroDays()
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        var handler = Rebuilder(context);
        await handler.HandleAsync(Yesterday);
        await handler.HandleAsync(Yesterday);
        var snapshot = Assert.Single(await context.DailyAnalyticsSnapshots.ToListAsync());
        Assert.Equal(2, snapshot.JobsCreated);
        Assert.Equal(1, snapshot.ReportsCreated);
        Assert.Equal(Now, snapshot.CalculatedAtUtc);
        await handler.HandleAsync(Yesterday.AddDays(-3));
        var zero = await context.DailyAnalyticsSnapshots.FindAsync(Yesterday.AddDays(-3));
        Assert.NotNull(zero);
        Assert.Equal(0, zero!.JobsCreated);
        Assert.Equal(0, zero.ReportsCreated);
    }

    [Fact]
    public async Task StartupCatchup_FillsAllMissingDaysIncludingZeroActivity()
    {
        await using var context = CreateContext();
        context.Jobs.Add(new Job { Id = 1, Salary = 30000m, CreatedAtUtc = VietnamAnalyticsCalendar.StartUtc(Yesterday.AddDays(-2)) });
        await context.SaveChangesAsync();
        await Rebuilder(context).RefreshHistoricalAsync();
        var rows = await context.DailyAnalyticsSnapshots.OrderBy(row => row.StatsDate).ToListAsync();
        Assert.Equal(3, rows.Count);
        Assert.Equal(new long[] { 1, 0, 0 }, rows.Select(row => row.JobsCreated));
        Assert.All(rows, row => Assert.True(row.StatsDate < Today));
        await Rebuilder(context).RefreshHistoricalAsync();
        Assert.Equal(3, await context.DailyAnalyticsSnapshots.CountAsync());
    }

    [Fact]
    public async Task EmptyDatabase_CatchupCreatesYesterdayAndOverviewReturnsZero()
    {
        await using var context = CreateContext();
        await Rebuilder(context).RefreshHistoricalAsync();
        var snapshot = Assert.Single(await context.DailyAnalyticsSnapshots.ToListAsync());
        Assert.Equal(Yesterday, snapshot.StatsDate);
        Assert.Equal(0, snapshot.JobsCreated);
        Assert.Equal(0, (await Aggregator(context).GetOverviewAsync()).ReportsCreated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HardDeletion_InvalidatesSnapshotsAndOverviewRecounts(bool useAsync)
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        await Rebuilder(context).HandleAsync(Yesterday);
        var job = await context.Jobs.FindAsync(2L);
        var report = await context.Reports.FindAsync(1L);
        context.Remove(job!);
        context.Remove(report!);
        if (useAsync) await context.SaveChangesAsync();
        else context.SaveChanges();

        Assert.Empty(await context.DailyAnalyticsSnapshots.ToListAsync());
        var overview = await Aggregator(context).GetOverviewAsync(Yesterday, Yesterday);
        Assert.Equal(1, overview.JobsCreated);
        Assert.Equal(0, overview.ReportsCreated);
    }

    [Fact]
    public async Task MovingCreationDate_InvalidatesBothOriginalAndNewDays()
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        var previous = Yesterday.AddDays(-1);
        await Rebuilder(context).HandleAsync(previous);
        await Rebuilder(context).HandleAsync(Yesterday);
        (await context.Jobs.FindAsync(2L))!.CreatedAtUtc = VietnamAnalyticsCalendar.StartUtc(previous);
        await context.SaveChangesAsync();

        Assert.Empty(await context.DailyAnalyticsSnapshots.ToListAsync());
        Assert.Equal(2, (await Aggregator(context).GetOverviewAsync(previous, previous)).JobsCreated);
        Assert.Equal(1, (await Aggregator(context).GetOverviewAsync(Yesterday, Yesterday)).JobsCreated);
    }

    [Fact]
    public async Task BackdatedInsert_InvalidatesAnExistingZeroSnapshot()
    {
        await using var context = CreateContext();
        await Rebuilder(context).HandleAsync(Yesterday);
        context.Reports.Add(new Report { Id = 1, CreatedAtUtc = VietnamAnalyticsCalendar.StartUtc(Yesterday) });
        await context.SaveChangesAsync();
        Assert.Empty(await context.DailyAnalyticsSnapshots.ToListAsync());
        Assert.Equal(1, (await Aggregator(context).GetOverviewAsync(Yesterday, Yesterday)).ReportsCreated);
        await Rebuilder(context).RefreshHistoricalAsync();
        Assert.Equal(1, (await context.DailyAnalyticsSnapshots.SingleAsync()).ReportsCreated);
    }

    [Fact]
    public async Task StatusChanges_LeaveCreationCountsUnchanged()
    {
        await using var context = CreateContext();
        await SeedBoundaryDataAsync(context);
        await Rebuilder(context).HandleAsync(Yesterday);
        var job = (await context.Jobs.FindAsync(2L))!;
        job.Status = JobStatus.Closed;
        await new JobRepository(context).UpdateAsync(job);
        (await context.Reports.FindAsync(1L))!.Status = ReportStatus.Resolved;
        await context.SaveChangesAsync();
        Assert.Single(await context.DailyAnalyticsSnapshots.ToListAsync());
        var overview = await Aggregator(context).GetOverviewAsync(Yesterday, Yesterday);
        Assert.Equal(2, overview.JobsCreated);
        Assert.Equal(1, overview.ReportsCreated);
    }

    [Theory]
    [InlineData("2026-10-22", "2026-10-21", 7302)]
    [InlineData("2026-10-22", "2026-10-23", 7303)]
    [InlineData("2024-10-22", "2026-10-22", 7302)]
    [InlineData("0001-01-01", "0001-01-01", 7302)]
    public async Task InvalidRanges_UseApplicationErrorCodes(string from, string to, int code)
    {
        await using var context = CreateContext();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Aggregator(context).GetOverviewAsync(DateOnly.Parse(from), DateOnly.Parse(to)));
        Assert.Equal(code, exception.ErrorCode.Code);
    }

    [Fact]
    public async Task VietnamToday_IsAcceptedAfterLocalMidnightBeforeUtcMidnight()
    {
        var clock = new FixedClock(new DateTime(2026, 10, 21, 18, 0, 0, DateTimeKind.Utc));
        await using var context = CreateContext();
        var overview = await new HybridAnalyticsAggregator(new AnalyticsRepository(context), clock).GetOverviewAsync(Today, Today);
        Assert.Equal(Today, overview.To);
        Assert.Equal(0, overview.JobsCreated);
        await Assert.ThrowsAsync<AppException>(() => new RebuildDailyAnalyticsHandler(
            new AnalyticsRepository(context), new EfUnitOfWork(context), clock).HandleAsync(Today));
    }

    [Theory]
    [InlineData("2026-10-21T16:59:59Z", "2026-10-21T17:05:00Z")]
    [InlineData("2026-10-21T17:04:59Z", "2026-10-21T17:05:00Z")]
    [InlineData("2026-10-21T17:05:00Z", "2026-10-22T17:05:00Z")]
    [InlineData("2026-10-22T03:00:00Z", "2026-10-22T17:05:00Z")]
    public void Worker_SchedulesAtFiveMinutesAfterVietnamMidnight(string now, string expected)
    {
        Assert.Equal(DateTime.Parse(expected).ToUniversalTime(),
            AnalyticsAggregationWorker.GetNextRunUtc(DateTime.Parse(now).ToUniversalTime()));
    }

    private static AnalyticsTestDbContext CreateContext() => new(new DbContextOptionsBuilder<CampusJobDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static HybridAnalyticsAggregator Aggregator(CampusJobDbContext context) =>
        new(new AnalyticsRepository(context), new FixedClock(Now));

    private static RebuildDailyAnalyticsHandler Rebuilder(CampusJobDbContext context) =>
        new(new AnalyticsRepository(context), new EfUnitOfWork(context), new FixedClock(Now));

    private static async Task SeedBoundaryDataAsync(CampusJobDbContext context)
    {
        var start = VietnamAnalyticsCalendar.StartUtc(Yesterday);
        var today = VietnamAnalyticsCalendar.StartUtc(Today);
        var dates = new[] { start.AddSeconds(-1), start, today.AddSeconds(-1), today, Now.AddSeconds(-1), Now, today.AddDays(1) };
        context.Jobs.AddRange(dates.Select((date, index) => new Job { Id = index + 1, Salary = 30000m, CreatedAtUtc = date }));
        context.Reports.AddRange(new Report { Id = 1, CreatedAtUtc = start },
            new Report { Id = 2, CreatedAtUtc = today }, new Report { Id = 3, CreatedAtUtc = Now.AddSeconds(1) });
        await context.SaveChangesAsync();
    }

    private sealed class FixedClock(DateTime now) : IClock { public DateTime UtcNow => now; }

    private sealed class AnalyticsTestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }
}
