using System.Data;
using System.Data.Common;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public sealed class AnalyticsRepositoryTranslationTests
{
    [Fact]
    public async Task Queries_TranslateToMySqlWithServerSideAggregationAndBoundedPaging()
    {
        var capture = new CaptureCommands();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).AddInterceptors(new OfflineConnection(), capture).Options);
        var repository = new AnalyticsRepository(context);
        var now = new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc);
        var period = new AnalyticsPeriod(new(2026, 10, 1), new(2026, 10, 21));
        await repository.GetDailyActivityAsync(period.StartUtc, period.EndUtcExclusive, now);
        Assert.Equal(5, capture.Commands.Count);
        Assert.All(capture.Commands, sql => Assert.Contains("GROUP BY", sql));
        await repository.GetManagerSnapshotAsync();
        await repository.GetSystemAdminDashboardAsync(period, now);
        Assert.Contains(capture.Commands, sql => sql.Contains("COUNT(DISTINCT", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(capture.Commands, sql => sql.Contains("GROUP BY") && sql.Contains("JOBSEEKER") && sql.Contains("RECRUITER"));
        await repository.GetActiveUsersAsync("RECRUITER");
        await repository.GetAdminReportAsync(period, now);
        Assert.Contains(capture.Commands, sql => sql.Contains("GROUP BY") && sql.Contains("DATE_ADD"));
        Assert.Contains(capture.Commands, sql => sql.Contains("LOGIN_SUCCESS") && sql.Contains("USER_LOGIN") && sql.Contains("SYSTEM_ERROR"));
        foreach (var sort in Enum.GetValues<JobPerformanceSort>())
        {
            var report = await repository.GetJobPostingPerformanceAsync(new()
            {
                CategoryId = 2, RecruiterId = " recruiter ", Status = CampusJob.Domain.Enums.JobStatus.Open,
                PageNumber = 2, PageSize = 10, SortBy = sort
            }, period, now);
            Assert.Equal(0, report.TotalJobs);
            var pageSql = capture.Commands.Last();
            Assert.Contains("ORDER BY", pageSql);
            Assert.Contains("LIMIT", pageSql);
            Assert.Contains("OFFSET", pageSql);
            Assert.Contains("category_id", pageSql);
            Assert.Contains("recruiter_id", pageSql);
            Assert.Contains("job_status", pageSql);
            Assert.Contains("EXISTS", pageSql);
        }
    }

    [Fact]
    public async Task SnapshotQueries_TranslateToMySqlCountsAndDateRanges()
    {
        var capture = new CaptureCommands { CountAsLong = true };
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).AddInterceptors(new OfflineConnection(), capture).Options);
        var repository = new AnalyticsRepository(context);
        var start = new DateTime(2026, 10, 20, 17, 0, 0, DateTimeKind.Utc);
        var counts = await repository.CalculateAsync(start, start.AddDays(1));
        Assert.Equal(0, counts.JobsCreated);
        Assert.Equal(0, counts.ReportsCreated);
        Assert.Equal(2, capture.Commands.Count);
        Assert.All(capture.Commands, sql =>
        {
            Assert.StartsWith("SELECT COUNT(*)", sql);
            Assert.Contains("`created_at` >=", sql);
            Assert.Contains("`created_at` <", sql);
            Assert.DoesNotContain("job_status", sql);
        });
        Assert.Null(await repository.GetFirstSourceDateAsync());
        Assert.Empty(await repository.GetSnapshotsAsync(new(2026, 10, 20), new(2026, 10, 22)));
        Assert.Contains("daily_analytics_snapshots", capture.Commands.Last());
        Assert.Contains("`stats_date` >=", capture.Commands.Last());
        Assert.Contains("`stats_date` <", capture.Commands.Last());

        var dates = new HashSet<DateOnly> { new(2026, 10, 20), new(2026, 10, 21) };
        var invalidationSql = context.DailyAnalyticsSnapshots.Where(row => dates.Contains(row.StatsDate)).ToQueryString();
        Assert.Contains("IN (", invalidationSql);
        Assert.Contains("2026-10-20", invalidationSql);
    }

    [Fact]
    public async Task SystemLogReport_TranslatesToMySqlAggregationWithVietnamDates()
    {
        var capture = new CaptureCommands();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).AddInterceptors(new OfflineConnection(), capture).Options);
        using var services = new ServiceCollection().BuildServiceProvider();
        var repository = new SystemLogRepository(context,
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<SystemLogRepository>.Instance);
        var start = new DateTime(2026, 10, 19, 17, 0, 0, DateTimeKind.Utc);

        var report = await repository.GetSystemLogReportAsync(start, start.AddDays(3));

        Assert.Equal(0, report.TotalEvents);
        Assert.Equal(5, capture.Commands.Count);
        Assert.All(capture.Commands, sql =>
        {
            Assert.Contains("GROUP BY", sql);
            Assert.Contains("COUNT(", sql);
            Assert.Contains("`created_at` >=", sql);
            Assert.Contains("`created_at` <", sql);
        });
        Assert.Contains("LOGIN_FAILED", capture.Commands[0]);
        Assert.Contains("CASE", capture.Commands[0]);
        Assert.Contains("LIMIT", capture.Commands[3]);
        Assert.Contains("DATE_ADD", capture.Commands[4]);
    }

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureCommands : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public bool CountAsLong { get; init; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            var table = new DataTable();
            if (command.CommandText.StartsWith("SELECT COUNT(*)", StringComparison.Ordinal) &&
                !command.CommandText.Contains("GROUP BY", StringComparison.Ordinal))
            {
                table.Columns.Add("Count", CountAsLong ? typeof(long) : typeof(int));
                table.Rows.Add(0);
            }
            else if (command.CommandText.StartsWith("SELECT MIN(", StringComparison.Ordinal))
            {
                table.Columns.Add("Minimum", typeof(DateTime));
                table.Rows.Add(DBNull.Value);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
