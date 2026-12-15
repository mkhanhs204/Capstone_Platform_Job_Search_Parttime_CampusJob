using System.Data;
using System.Data.Common;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Integration.Tests;

public class ListFilteringRepositoryTests
{
    private static readonly DateTime From = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, true)]
    [InlineData(true, null)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Community_EnforcesVisibilityAndCombinesFilters(bool canManage, bool? isHidden)
    {
        var capture = new CaptureCommand();
        await using var context = CreateContext(capture);

        await new PostRepository(context).GetCommunityPostsAsync(100, 11, new CommunityPostFilters
        {
            Search = " tips ", Type = PostType.Tip, AuthorId = " author ", IsHidden = isHidden,
            FromDateUtc = From, ToDateUtc = To
        }, canManage);

        AssertBoundedQuery(capture);
        AssertParameter(capture, "TIP");
        AssertParameter(capture, "author");
        AssertDateRange(capture);
        Assert.Contains(capture.Parameters, value => value is string text && text.Contains("tips") && !text.Contains(" tips "));
        var where = capture.Sql[capture.Sql.IndexOf("WHERE", StringComparison.Ordinal)..];
        if (!canManage)
        {
            Assert.Contains("NOT", where);
            Assert.Contains("is_hidden", where);
        }
        else if (isHidden.HasValue)
        {
            Assert.Contains("is_hidden", where);
            AssertParameter(capture, isHidden.Value);
        }
        else
        {
            Assert.DoesNotContain("is_hidden", where);
        }
    }

    [Fact]
    public async Task ManagerReports_ContinuesByCreatedTimeAndIdAcrossTheFiftyRowBoundary()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var context = new CampusJobDbContext(options);
        context.Users.Add(new User { Id = "reporter", Username = "reporter", Email = "reporter@example.test" });
        // IDs 43–45 are older than the cursor. ID 2 is newer. IDs 42 and 51 share a timestamp.
        var reports = Enumerable.Range(1, 63).Select(id => new Report
        {
            Id = id, ReporterId = "reporter", TargetId = "reporter", TargetType = ReportTargetType.User,
            Reason = "Test", CreatedAtUtc = From.AddMinutes(id switch { 2 => 60, 42 => 51, 63 => 35, _ => id }),
            Status = id <= 14 ? ReportStatus.Pending : id <= 43 ? ReportStatus.Resolved : ReportStatus.Rejected
        }).ToList();
        context.Reports.AddRange(reports);
        await context.SaveChangesAsync();
        var handler = new GetReportsHandler(new ReportRepository(context), new());
        var first = (await handler.HandleAsync(new() { Limit = 50 }, "manager", canManage: true)).Value;
        Assert.True(first.HasMore);
        Assert.Equal(42L, first.NextAfterId);
        var second = (await handler.HandleAsync(new() { Limit = 50, AfterId = first.NextAfterId },
            "manager", canManage: true)).Value;
        Assert.False(second.HasMore);
        Assert.Equal(reports.OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id).Select(r => r.Id),
            first.Items.Concat(second.Items).Select(r => r.Id));
    }

    [Fact]
    public async Task ManagerReports_TranslatesTimeAndIdCursorToASingleMySqlQuery()
    {
        var capture = new CaptureCommand();
        await using var context = CreateContext(capture);
        await new ReportRepository(context).GetReportsAsync(100, 51, new(), null);
        Assert.Equal(1, capture.Executions);
        AssertParameter(capture, 100L);
        Assert.Contains("created_at", capture.Sql[capture.Sql.IndexOf("WHERE", StringComparison.Ordinal)..capture.Sql.IndexOf("ORDER BY", StringComparison.Ordinal)]);
        Assert.Contains("LIMIT", capture.Sql);
    }

    [Fact]
    public async Task Reports_CombinesTargetReporterStatusSearchDatesAndCursorBeforePaging()
    {
        var capture = new CaptureCommand();
        await using var context = CreateContext(capture);

        await new ReportRepository(context).GetReportsAsync(100, 11, new()
        {
            Status = ReportStatus.Pending, TargetType = ReportTargetType.Post, TargetId = " 42 ",
            Search = " spam ", FromDateUtc = From, ToDateUtc = To
        }, "reporter");

        AssertBoundedQuery(capture);
        AssertParameter(capture, "PENDING");
        AssertParameter(capture, "POST");
        AssertParameter(capture, "42");
        AssertParameter(capture, "reporter");
        AssertDateRange(capture);
        Assert.Contains(capture.Parameters, value => value is string text && text.Contains("spam") && !text.Contains(" spam "));
        Assert.True(capture.Sql.IndexOf("WHERE", StringComparison.Ordinal) < capture.Sql.IndexOf("LIMIT", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PendingJobs_AlwaysScopesQueueAndAppliesAllFilters()
    {
        var capture = new CaptureCommand();
        await using var context = CreateContext(capture);

        await new ModerationRepository(context).GetPendingJobsAsync(100, 11, new()
        {
            RecruiterId = " recruiter ", CategoryId = 3, Status = JobStatus.Draft,
            AiModerationStatus = JobAiModerationStatus.Flagged, IsHidden = false, Urgent = true,
            Search = " barista ", FromDateUtc = From, ToDateUtc = To
        });

        AssertBoundedQuery(capture);
        Assert.Contains("manager_moderation_status", capture.Sql);
        Assert.Contains("PENDING", capture.Sql);
        AssertParameter(capture, "recruiter");
        AssertParameter(capture, 3);
        AssertParameter(capture, "DRAFT");
        AssertParameter(capture, "FLAGGED");
        AssertParameter(capture, false);
        AssertParameter(capture, true);
        AssertDateRange(capture);
        Assert.Contains(capture.Parameters, value => value is string text && text.Contains("barista") && !text.Contains(" barista "));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublicJobsTranslateAiAndManagerApprovalToMySql(bool search)
    {
        var capture = new CaptureCommand { StopAfterCapture = true };
        await using var context = CreateContext(capture);
        var repository = new JobRepository(context);

        if (search)
            await Assert.ThrowsAsync<CapturedSqlException>(() => repository.SearchActiveJobsAsync(new(null, null, null, null, null, null, null, null)));
        else
            await Assert.ThrowsAsync<CapturedSqlException>(() => repository.GetFeaturedJobsAsync());

        Assert.Equal(1, capture.Executions);
        var where = capture.Sql[capture.Sql.IndexOf("WHERE", StringComparison.Ordinal)..];
        Assert.Contains("ai_moderation_status", where);
        Assert.Contains("manager_moderation_status", where);
        Assert.Contains("FLAGGED", where);
        Assert.Contains("APPROVED", where);
        Assert.Contains("NOT_REQUIRED", where);
        Assert.Contains(" OR ", where);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PostDetailScopesVisibilityAndProjectsRelatedDataInMySql(bool canManage)
    {
        var capture = new CaptureCommand();
        await using var context = CreateContext(capture);

        await new PostRepository(context).GetPostDetailAsync(42, canManage);

        Assert.Equal(1, capture.Executions);
        AssertParameter(capture, 42L);
        Assert.Contains("users", capture.Sql);
        Assert.Contains("post_likes", capture.Sql);
        Assert.Contains("post_comments", capture.Sql);
        Assert.Contains("is_deleted", capture.Sql);
        var where = capture.Sql[capture.Sql.LastIndexOf("WHERE", StringComparison.Ordinal)..];
        if (canManage)
            Assert.DoesNotContain("is_hidden", where);
        else
            Assert.Contains("is_hidden", where);
    }

    private static void AssertBoundedQuery(CaptureCommand capture)
    {
        Assert.Equal(1, capture.Executions);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("DESC", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        AssertParameter(capture, 100L);
        AssertParameter(capture, 11);
    }

    private static void AssertDateRange(CaptureCommand capture)
    {
        Assert.Contains(">=", capture.Sql);
        Assert.Contains("<=", capture.Sql);
        AssertParameter(capture, From);
        AssertParameter(capture, To);
    }

    private static void AssertParameter(CaptureCommand capture, object expected) =>
        Assert.Contains(capture.Parameters, value => Equals(value, expected));

    internal static CampusJobDbContext CreateContext(CaptureCommand capture) => new(
        new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), capture)
            .Options);

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CapturedSqlException : Exception { }

    internal sealed class CaptureCommand : DbCommandInterceptor
    {
        public string Sql { get; private set; } = string.Empty;
        public List<object?> Parameters { get; private set; } = [];
        public int Executions { get; private set; }
        public bool StopAfterCapture { get; init; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Executions++;
            Sql = command.CommandText;
            Parameters = command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToList();
            // Split queries buffer schema even for an empty result. SQL-only tests stop after translation;
            // actual graph materialization is covered by the MySQL recruitment tests.
            if (StopAfterCapture) throw new CapturedSqlException();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(
                new DataTable().CreateDataReader()));
        }
    }
}
