using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetManagerDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetSystemAdminDashboard;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Caching;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public sealed class AnalyticsEndpointTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private static readonly DateTime Now = new(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc);
    private const string Period = "fromDate=2026-10-20&toDate=2026-10-21";

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(DashboardsController).Assembly);
        builder.Services.AddApplication();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        builder.Services.AddScoped<CampusJobDbContext>(_ => new AnalyticsTestDbContext(options));
        builder.Services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        builder.Services.AddSingleton<ICacheService>(new RedisCacheService());
        builder.Services.AddSingleton<IClock>(new FixedClock());
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddCustomAuthorization();
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        using (var scope = _app.Services.CreateScope())
            await SeedAsync(scope.ServiceProvider.GetRequiredService<CampusJobDbContext>());
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("dashboards/manager")]
    [InlineData("dashboards/system-admin")]
    [InlineData("admin/reports")]
    [InlineData("analytics/operational-statistics")]
    [InlineData("analytics/overview")]
    [InlineData("analytics/job-posting-performance")]
    [InlineData("analytics/operational-statistics/export")]
    [InlineData("analytics/job-posting-performance/export")]
    public async Task Endpoints_RequireAuthenticationAndPrivilegedRoles(string route)
    {
        using var unauthenticated = await _client.GetAsync($"/api/{route}?{Period}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        foreach (var role in new[] { "RECRUITER", "JOBSEEKER" })
        {
            As(role, role == "RECRUITER" ? "recruiter" : "seeker");
            using var forbidden = await _client.GetAsync($"/api/{route}?{Period}");
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
    }

    [Theory]
    [InlineData("MANAGER", "manager")]
    [InlineData("ADMIN", "admin")]
    public async Task Overview_ReturnsCreationCountsWithInclusiveVietnamDates(string role, string user)
    {
        As(role, user);
        var overview = await _client.GetFromJsonAsync<AnalyticsOverviewDto>(
            "/api/analytics/overview?from=2026-10-20&to=2026-10-21");
        Assert.NotNull(overview);
        Assert.Equal(new DateOnly(2026, 10, 20), overview!.From);
        Assert.Equal(new DateOnly(2026, 10, 21), overview.To);
        Assert.Equal(2, overview.JobsCreated);
        Assert.Equal(6, overview.ReportsCreated);
    }

    [Fact]
    public async Task AdminReport_RequiresCurrentAdminAccessAndValidDates()
    {
        As("MANAGER", "manager");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/admin/reports?{Period}")).StatusCode);
        As("ADMIN", "seeker");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/admin/reports?{Period}")).StatusCode);
        As("ADMIN", "pending");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/admin/reports?{Period}")).StatusCode);
        As("ADMIN", "admin");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/admin/reports?fromDate=0001-01-01&toDate=0001-01-02")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/admin/reports?fromDate=2026-10-21&toDate=2026-10-20")).StatusCode);
    }

    [Fact]
    public async Task AdminReport_UsesVietnamBoundariesEffectiveStatusesAndExactActivityCountsWithoutWriting()
    {
        var start = new DateTime(2026, 10, 19, 17, 0, 0, DateTimeKind.Utc);
        var end = start.AddDays(2);
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.Users.AddRange(new[]
            {
                ("legacy", 4L, start, AccountStatus.Active, false),
                ("before", 4L, start.AddSeconds(-1), AccountStatus.Active, true),
                ("after", 3L, end, AccountStatus.Active, true),
                ("blocked", 4L, Now.AddYears(-1), AccountStatus.Blocked, false),
                ("suspended", 4L, Now.AddYears(-1), AccountStatus.Suspended, true),
                ("inactive", 4L, Now.AddYears(-1), AccountStatus.Deactivated, false)
            }.Select(row => new User { Id = row.Item1, Username = row.Item1, Email = row.Item1 + "@test.local", RoleId = row.Item2,
                CreatedAtUtc = row.Item3, AccountStatus = row.Item4, EmailVerifiedAtUtc = row.Item5 ? Now : null }));
            context.SystemLogs.AddRange(Enumerable.Range(0, 25).Select(index => new SystemLog
            {
                Id = 100 + index, EventType = "AAA_EVENT_" + index, CreatedAtUtc = Now
            }));
            context.SystemLogs.AddRange(
                new SystemLog { Id = 200, EventType = "LOGIN_SUCCESS", CreatedAtUtc = start },
                new SystemLog { Id = 201, EventType = "USER_LOGIN", CreatedAtUtc = end.AddSeconds(-1) },
                new SystemLog { Id = 202, EventType = "SYSTEM_ERROR", CreatedAtUtc = end.AddSeconds(-1) },
                new SystemLog { Id = 203, EventType = "SYSTEM_ERROR", CreatedAtUtc = end });
            context.ModerationActions.AddRange(
                new ModerationAction { Id = 1, ModeratorId = "admin", TargetId = "seeker", ContentType = ModerationActionContentType.User, Action = ModerationActionAction.ChangeAccountStatus, CreatedAtUtc = Now },
                new ModerationAction { Id = 2, ModeratorId = "admin", TargetId = "seeker", ContentType = ModerationActionContentType.User, Action = ModerationActionAction.ChangeAccountStatus, CreatedAtUtc = start.AddSeconds(-1) },
                new ModerationAction { Id = 3, ModeratorId = "admin", TargetId = "200", ContentType = ModerationActionContentType.Job, Action = ModerationActionAction.Hide, CreatedAtUtc = Now });
            await context.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var report = (await _client.GetFromJsonAsync<AdminReportDto>($"/api/admin/reports?{Period}"))!;
        Assert.Equal("Asia/Ho_Chi_Minh", report.TimeZone);
        Assert.Equal(11, report.TotalUsers);
        Assert.Equal(6, report.ActiveUsers);
        Assert.Equal(4, report.NewUsers);
        Assert.Equal(1, report.PreviousNewUsers);
        Assert.Equal(11, report.StatusDistribution.Sum(row => row.Count));
        Assert.Equal(2, report.StatusDistribution.Single(row => row.Status == "PENDING_VERIFICATION").Count);
        Assert.Equal(1, report.StatusDistribution.Single(row => row.Status == "BLOCKED").Count);
        Assert.Equal(new DateOnly(2026, 5, 1), report.GrowthFromDate);
        Assert.Equal(7, report.Growth.Sum(row => row.NewUsers));
        Assert.Equal(3, report.Growth.Single(row => row.Date == new DateOnly(2026, 10, 20)).NewUsers);
        Assert.Equal(2, report.SuccessfulLogins);
        Assert.Equal(1, report.SystemErrors);
        Assert.Equal(1, report.AccountStatusChanges);
        using var verification = _app.Services.CreateScope();
        Assert.Equal(11, await verification.ServiceProvider.GetRequiredService<CampusJobDbContext>().Users.CountAsync());
    }

    [Fact]
    public async Task SystemAdminDashboard_IsAdminOnlyAndReturnsStoredOverview()
    {
        As("MANAGER", "manager");
        using var forbidden = await _client.GetAsync($"/api/dashboards/system-admin?{Period}");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        As("ADMIN", "admin");
        var dashboard = await _client.GetFromJsonAsync<SystemAdminDashboardDto>($"/api/dashboards/system-admin?{Period}");
        Assert.NotNull(dashboard);
        Assert.Equal(5, dashboard!.TotalUsers);
        Assert.Equal(4, dashboard.ActiveUsers);
        Assert.Equal(3, dashboard.NewUsers);
        Assert.Equal(4, dashboard.RoleDistribution.Count);
        Assert.Equal(3, dashboard.AccountGrowth.Sum(row => row.NewUsers));
        Assert.Equal(2, dashboard.AccountGrowth.Sum(row => row.NewJobSeekers));
        Assert.Equal(1, dashboard.AccountGrowth.Sum(row => row.NewRecruiters));
        Assert.Equal(0, dashboard.PreviousNewUsers);
        Assert.Equal(2, dashboard.ActiveUserTrend.Count);
        Assert.All(dashboard.ActiveUserTrend, row => Assert.Equal(0, row.ActiveUsers));
        Assert.Single(dashboard.RecentActivities);
        Assert.Equal("latest", dashboard.LatestBackup!.BackupName);
        Assert.Equal("Failed", dashboard.LatestBackup.Status);
    }

    [Fact]
    public async Task SystemAdminDashboard_CountsDistinctDailyActorsAndPreviousRegistrationsWithoutWriting()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.Users.Add(new User { Id = "history", Username = "history", Email = "history@test.local",
                RoleId = 4, AccountStatus = AccountStatus.Active, CreatedAtUtc = Now.Date.AddDays(-2) });
            context.SystemLogs.AddRange(
                new SystemLog { Id = 10, ActorUserId = "seeker", EventType = "LOGIN_SUCCESS", CreatedAtUtc = Now.Date.AddDays(-1).AddHours(9) },
                new SystemLog { Id = 11, ActorUserId = "seeker", EventType = "PROFILE_UPDATED", CreatedAtUtc = Now.Date.AddDays(-1).AddHours(10) },
                new SystemLog { Id = 12, ActorUserId = "recruiter", EventType = "LOGIN_SUCCESS", CreatedAtUtc = Now.Date.AddDays(-1).AddHours(11) },
                new SystemLog { Id = 13, ActorUserId = "admin", ActorDisplayName = "Administrator", Message = "Reviewed an account", EventType = "ACCOUNT_UPDATED", CreatedAtUtc = Now },
                new SystemLog { Id = 14, ActorUserId = "admin", EventType = "LOGIN_SUCCESS", CreatedAtUtc = Now.AddMinutes(-5) },
                new SystemLog { Id = 15, ActorUserId = "", EventType = "SYSTEM_EVENT", CreatedAtUtc = Now },
                new SystemLog { Id = 16, ActorUserId = "seeker", EventType = "LOGIN_SUCCESS", CreatedAtUtc = Now.Date.AddDays(-2).AddHours(23) },
                new SystemLog { Id = 17, ActorUserId = "recruiter", EventType = "LOGIN_SUCCESS", CreatedAtUtc = Now.Date.AddDays(1) });
            await context.SaveChangesAsync();
        }

        As("ADMIN", "admin");
        var dashboard = await _client.GetFromJsonAsync<SystemAdminDashboardDto>($"/api/dashboards/system-admin?{Period}");
        Assert.NotNull(dashboard);
        Assert.Collection(dashboard!.ActiveUserTrend,
            row => { Assert.Equal(new DateOnly(2026, 10, 20), row.Date); Assert.Equal(2, row.ActiveUsers); },
            row => { Assert.Equal(new DateOnly(2026, 10, 21), row.Date); Assert.Equal(1, row.ActiveUsers); });
        Assert.Equal(1, dashboard.PreviousNewUsers);
        Assert.Equal(3, dashboard.NewUsers);
        Assert.Equal(2, dashboard.AccountGrowth.Sum(row => row.NewJobSeekers));
        Assert.Equal(1, dashboard.AccountGrowth.Sum(row => row.NewRecruiters));
        var activity = Assert.Single(dashboard.RecentActivities, row => row.Id == 13);
        Assert.Equal("Administrator", activity.ActorDisplayName);
        Assert.Equal("Reviewed an account", activity.Message);
        using var verificationScope = _app.Services.CreateScope();
        var database = verificationScope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(10, await database.SystemLogs.CountAsync());
        Assert.Equal(6, await database.Users.CountAsync());
    }

    [Fact]
    public async Task Dashboards_ExcludeUnverifiedAccountsFromActiveAndKeepRestrictions()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.Users.AddRange(
                new User { Id = "legacy", Username = "legacy", Email = "legacy@test.local", RoleId = 4,
                    AccountStatus = AccountStatus.Active, EmailVerifiedAtUtc = null, CreatedAtUtc = Now },
                new User { Id = "blocked", Username = "blocked", Email = "blocked@test.local", RoleId = 4,
                    AccountStatus = AccountStatus.Blocked, EmailVerifiedAtUtc = null, CreatedAtUtc = Now });
            await context.SaveChangesAsync();
        }

        As("ADMIN", "admin");
        var dashboard = await _client.GetFromJsonAsync<SystemAdminDashboardDto>($"/api/dashboards/system-admin?{Period}");
        Assert.Equal(7, dashboard!.TotalUsers);
        Assert.Equal(4, dashboard.ActiveUsers);
        Assert.Equal(1, Assert.Single(dashboard.RoleDistribution, row => row.Role == "JOBSEEKER").ActiveUsers);
        As("MANAGER", "manager");
        var manager = await _client.GetFromJsonAsync<ManagerDashboardDto>($"/api/dashboards/manager?{Period}");
        Assert.Equal(2, manager!.Attention.UsersPendingVerification);
        Assert.Equal(2, manager.Statistics.ActiveUsers);
    }

    [Fact]
    public async Task ManagerDashboard_ReturnsAttentionQueueAndHistoricalPlusLiveStatistics()
    {
        As("MANAGER", "manager");
        var dashboard = await _client.GetFromJsonAsync<ManagerDashboardDto>($"/api/dashboards/manager?{Period}");
        Assert.NotNull(dashboard);
        Assert.Equal(1, dashboard!.Attention.PendingModerationJobs);
        Assert.Equal(2, dashboard.Attention.UnresolvedReports);
        Assert.Equal(1, dashboard.Attention.UsersPendingVerification);
        Assert.Equal(1, dashboard.Attention.UnverifiedRecruiters);
        Assert.Equal(200, Assert.Single(dashboard.Attention.PendingJobs).Id);
        Assert.Equal(6, dashboard.Attention.RecentReports.Count);
        Assert.Equal(100.50m, dashboard.Statistics.Revenue);
        Assert.Equal(2, dashboard.Statistics.Activity.Count);
    }

    [Fact]
    public async Task Statistics_UsesPaidPurchasesAndApplicationCohortAndRoleOnlyForUserMetrics()
    {
        As("MANAGER", "manager");
        var report = await _client.GetFromJsonAsync<OperationalStatisticsDto>(
            $"/api/analytics/operational-statistics?{Period}&role=%20jobseeker%20");
        Assert.NotNull(report);
        Assert.Equal("JOBSEEKER", report!.Role);
        Assert.Equal(1, report.ActiveUsers);
        Assert.Equal(2, report.NewUsers);
        Assert.Equal(2, report.JobsPosted);
        Assert.Equal(4, report.Applications);
        Assert.Equal(1, report.CompletedApplications);
        Assert.Equal(25m, report.CompletionRate);
        Assert.Equal(3, report.Transactions);
        Assert.Equal(1, report.PaidTransactions);
        Assert.Equal(100.50m, report.Revenue);
        Assert.Equal(6, report.ReportDistribution.Sum(row => row.Count));
        Assert.All(report.ReportDistribution, row => Assert.Equal(1, row.Count));
        Assert.Equal(report.Applications, report.WeeklyActivity.Sum(row => row.Applications));
    }

    [Fact]
    public async Task JobPerformance_IncludesOldActivePostingsAndKeepsTotalsIndependentOfPage()
    {
        As("MANAGER", "manager");
        var report = await _client.GetFromJsonAsync<PerformanceResponse>(
            $"/api/analytics/job-posting-performance?{Period}&pageSize=1&sortBy=Hired");
        Assert.NotNull(report);
        Assert.Equal(3, report!.TotalJobs);
        Assert.Equal(1, report.ExpiredJobs);
        Assert.Equal(4, report.Applications);
        Assert.Equal(3, report.SelectedApplications);
        Assert.Equal(2, report.HiredApplications);
        Assert.Equal(50m, report.HiringRate);
        Assert.Equal(200, Assert.Single(report.Jobs.Items).JobId);
        Assert.Equal(3, report.Jobs.TotalCount);
        Assert.True(report.Jobs.HasNextPage);
        Assert.False(report.ViewTrackingAvailable);
        Assert.Null(report.Views);
        Assert.Null(report.ViewToApplicationRate);
        Assert.Equal(4, report.Activity.Sum(row => row.Applications));

        var filtered = await _client.GetFromJsonAsync<PerformanceResponse>(
            $"/api/analytics/job-posting-performance?{Period}&categoryId=2&recruiterId=recruiter&status=Expired");
        Assert.Equal(1, filtered!.TotalJobs);
        Assert.Equal(300, Assert.Single(filtered.Jobs.Items).JobId);
        Assert.Equal(0m, filtered.HiringRate);
    }

    [Theory]
    [InlineData("dashboards/manager", "fromDate=2026-10-22&toDate=2026-10-21", 7302)]
    [InlineData("analytics/overview", "from=2026-10-21&to=2026-10-20", 7302)]
    [InlineData("analytics/overview", "from=invalid", 7302)]
    [InlineData("analytics/overview", "to=invalid", 7302)]
    [InlineData("analytics/overview", "to=2026-10-22", 7303)]
    [InlineData("analytics/overview", "from=2024-01-01&to=2026-10-21", 7302)]
    [InlineData("dashboards/manager", "fromDate=invalid", 7302)]
    [InlineData("dashboards/system-admin", "fromDate=2024-01-01&toDate=2026-10-21", 7302)]
    [InlineData("dashboards/system-admin", "toDate=invalid", 7302)]
    [InlineData("analytics/operational-statistics", "toDate=2026-10-22", 7303)]
    [InlineData("analytics/operational-statistics", "role=ADMIN", 7304)]
    [InlineData("analytics/operational-statistics", "fromDate=invalid", 7302)]
    [InlineData("analytics/job-posting-performance", "pageSize=101", 7305)]
    [InlineData("analytics/job-posting-performance", "pageSize=abc", 7305)]
    [InlineData("analytics/job-posting-performance", "pageNumber=2147483647", 7305)]
    [InlineData("analytics/job-posting-performance", "pageNumber=2147483648", 7305)]
    [InlineData("analytics/job-posting-performance", "categoryId=0", 7306)]
    [InlineData("analytics/job-posting-performance", "categoryId=abc", 7306)]
    [InlineData("analytics/job-posting-performance", "recruiterId=%20", 7307)]
    [InlineData("analytics/job-posting-performance", "recruiterId=", 7307)]
    [InlineData("analytics/job-posting-performance", "recruiterId=123456789012345678901234567890123456789012345678901", 7307)]
    [InlineData("analytics/job-posting-performance", "status=999", 7308)]
    [InlineData("analytics/job-posting-performance", "status=invalid", 7308)]
    [InlineData("analytics/job-posting-performance", "sortBy=999", 7309)]
    [InlineData("analytics/job-posting-performance", "sortBy=invalid", 7309)]
    [InlineData("analytics/operational-statistics/export", "role=ADMIN", 7304)]
    [InlineData("analytics/operational-statistics/export", "toDate=invalid", 7302)]
    [InlineData("analytics/job-posting-performance/export", "pageSize=101", 7305)]
    [InlineData("analytics/job-posting-performance/export", "status=invalid", 7308)]
    public async Task InvalidQueries_ReturnErrorCodeFormat(string route, string query, int expectedCode)
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync($"/api/{route}?{query}");
        await AssertApplicationErrorAsync(response, HttpStatusCode.BadRequest, expectedCode);
    }

    [Fact]
    public async Task Access_RechecksPersistedAccountRoleAndStatus()
    {
        As("ADMIN", "manager"); // A stale/elevated token cannot grant database privileges.
        using var mismatch = await _client.GetAsync($"/api/dashboards/system-admin?{Period}");
        await AssertApplicationErrorAsync(mismatch, HttpStatusCode.Forbidden, ErrorCode.AnalyticsForbidden.Code);
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Users.FindAsync("manager"))!.AccountStatus = AccountStatus.Suspended;
            await context.SaveChangesAsync();
        }
        As("MANAGER", "manager");
        using var suspended = await _client.GetAsync($"/api/analytics/operational-statistics?{Period}");
        await AssertApplicationErrorAsync(suspended, HttpStatusCode.Forbidden, ErrorCode.AccountBlockedOrInactive.Code);
        using var overview = await _client.GetAsync("/api/analytics/overview?from=2026-10-20&to=2026-10-21");
        await AssertApplicationErrorAsync(overview, HttpStatusCode.Forbidden, ErrorCode.AccountBlockedOrInactive.Code);
    }

    [Fact]
    public async Task Export_OverLimitReturnsErrorCodeFormat()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.Categories.Add(new Category { Id = 99, Name = "Bulk category" });
            context.Jobs.AddRange(Enumerable.Range(1000, 10001).Select(id => new Job
            {
                Id = id, RecruiterId = "recruiter", CategoryId = 99, Title = "Bulk job",
                Status = JobStatus.Open, Salary = 30000m, CreatedAtUtc = Now.Date
            }));
            await context.SaveChangesAsync();
        }
        As("MANAGER", "manager");
        using var response = await _client.GetAsync($"/api/analytics/job-posting-performance/export?{Period}&categoryId=99");
        await AssertApplicationErrorAsync(response, HttpStatusCode.BadRequest, ErrorCode.AnalyticsExportLimitExceeded.Code);
    }

    [Fact]
    public async Task EmptyPeriodAndFilters_ReturnZeroMetricsAndContinuousCharts()
    {
        As("MANAGER", "manager");
        var report = await _client.GetFromJsonAsync<OperationalStatisticsDto>(
            "/api/analytics/operational-statistics?fromDate=2026-01-01&toDate=2026-01-02");
        Assert.Equal(0, report!.Applications);
        Assert.Equal(0m, report.CompletionRate);
        Assert.Equal(0m, report.Revenue);
        Assert.Equal(2, report.Activity.Count);
        Assert.All(report.Activity, row => Assert.Equal(0, row.NewUsers));
        var performance = await _client.GetFromJsonAsync<PerformanceResponse>(
            $"/api/analytics/job-posting-performance?{Period}&categoryId=999");
        Assert.Equal(0, performance!.TotalJobs);
        Assert.Equal(0m, performance.HiringRate);
        Assert.Empty(performance.Jobs.Items);
        Assert.Equal(2, performance.Activity.Count);
    }

    [Fact]
    public async Task Export_IncludesAllFilteredJobsAndEscapesTextAndPreservesOperationalRecords()
    {
        As("MANAGER", "manager");
        using var response = await _client.GetAsync($"/api/analytics/job-posting-performance/export?{Period}&pageSize=1&pageNumber=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()));
        var csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"'=SUM(1,2)\"", csv);
        Assert.Contains("\"old job\"", csv);
        Assert.Contains("\"expired job\"", csv);
        using var statistics = await _client.GetAsync($"/api/analytics/operational-statistics/export?{Period}");
        Assert.Equal(HttpStatusCode.OK, statistics.StatusCode);
        Assert.Contains("100.50", await statistics.Content.ReadAsStringAsync());
        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(3, await context.Jobs.CountAsync());
        Assert.Equal(6, await context.Applications.CountAsync());
        Assert.Equal(PaymentStatus.Pending, (await context.RecruiterPackagePurchases.FindAsync(2L))!.Status);
    }

    private static async Task AssertApplicationErrorAsync(HttpResponseMessage response, HttpStatusCode status, int code)
    {
        Assert.Equal(status, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = document.RootElement;
        Assert.Equal(code, body.GetProperty("Code").GetInt32());
        Assert.Equal("Application Error", body.GetProperty("Title").GetString());
        Assert.Equal((int)status, body.GetProperty("Status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("Detail").GetString()));
        Assert.False(body.TryGetProperty("Errors", out _));
    }

    private void As(string role, string userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-Role");
        _client.DefaultRequestHeaders.Remove("X-Test-User");
        _client.DefaultRequestHeaders.Add("X-Test-Role", role);
        _client.DefaultRequestHeaders.Add("X-Test-User", userId);
    }

    private static async Task SeedAsync(CampusJobDbContext context)
    {
        var roles = new[] { new Role { Id = 1, Name = "ADMIN" }, new Role { Id = 2, Name = "MANAGER" },
            new Role { Id = 3, Name = "RECRUITER" }, new Role { Id = 4, Name = "JOBSEEKER" } };
        context.Roles.AddRange(roles);
        context.Users.AddRange(new[] { ("admin", 1L), ("manager", 2L), ("recruiter", 3L), ("seeker", 4L), ("pending", 4L) }
            .Select(row => new User { Id = row.Item1, Username = row.Item1, Email = row.Item1 + "@test.local",
                RoleId = row.Item2, AccountStatus = row.Item1 == "pending" ? AccountStatus.PendingVerification : AccountStatus.Active,
                EmailVerifiedAtUtc = row.Item1 == "pending" ? null : Now.AddMonths(-1),
                CreatedAtUtc = row.Item2 <= 2 ? Now.AddMonths(-1) : Now.Date.AddDays(row.Item1 == "pending" ? 0 : -1) }));
        context.Recruiters.Add(new Recruiter { Id = "recruiter", CompanyName = "Campus Cafe" });
        context.JobSeekers.Add(new JobSeeker { Id = "seeker" });
        context.Categories.AddRange(new Category { Id = 1, Name = "Cafe" }, new Category { Id = 2, Name = "Events" });
        context.Jobs.AddRange(
            new Job { Id = 100, RecruiterId = "recruiter", CategoryId = 1, Title = "old job", Status = JobStatus.Open, Salary = 30000m, CreatedAtUtc = Now.AddMonths(-1) },
            new Job { Id = 200, RecruiterId = "recruiter", CategoryId = 1, Title = "=SUM(1,2)", Status = JobStatus.Open,
                Salary = 30000m, ManagerModerationStatus = JobManagerModerationStatus.Pending, IsHidden = true, CreatedAtUtc = Now.Date.AddDays(-1) },
            new Job { Id = 300, RecruiterId = "recruiter", CategoryId = 2, Title = "expired job", Status = JobStatus.Expired,
                Salary = 30000m, CreatedAtUtc = Now.Date, ExpiredAtUtc = Now.AddHours(-1) });
        context.JobTimeSlots.AddRange(new JobTimeSlot { Id = 1, JobId = 100, Vacancies = 2 },
            new JobTimeSlot { Id = 2, JobId = 200, Vacancies = 3 });
        var applications = new[]
        {
            (1L, 100L, 1L, Now.Date.AddDays(-1), ApplicationStatus.Pending),
            (2L, 100L, 1L, Now.Date, ApplicationStatus.Confirmed),
            (3L, 200L, 2L, Now.Date.AddDays(-1), ApplicationStatus.Completed),
            (4L, 200L, 2L, Now.Date, ApplicationStatus.Offered),
            (5L, 100L, 1L, Now.Date.AddDays(-2), ApplicationStatus.Completed),
            (6L, 100L, 1L, Now.Date.AddDays(1), ApplicationStatus.Completed)
        };
        foreach (var row in applications)
        {
            var application = new ApplicationEntity { Id = row.Item1, JobId = row.Item2, JobTimeSlotId = row.Item3,
                JobSeekerId = "seeker", AppliedAtUtc = row.Item4 };
            application.MoveToTestStatus(row.Item5);
            context.Applications.Add(application);
        }
        context.Reports.AddRange(Enum.GetValues<ReportTargetType>().Select((type, index) => new Report
        {
            Id = index + 1, ReporterId = "seeker", TargetType = type, TargetId = "100", Reason = "review content",
            CreatedAtUtc = Now.Date.AddDays(-1), Status = index < 2 ? ReportStatus.Pending : ReportStatus.Resolved
        }));
        context.Packages.Add(new Package { Id = 1, Name = "Basic" });
        context.RecruiterPackagePurchases.AddRange(
            new RecruiterPackagePurchase { Id = 1, RecruiterId = "recruiter", PackageId = 1, PricePaid = 100.50m, Status = PaymentStatus.Paid, PurchasedAtUtc = Now.Date.AddDays(-1) },
            new RecruiterPackagePurchase { Id = 2, RecruiterId = "recruiter", PackageId = 1, PricePaid = 1000m, Status = PaymentStatus.Pending, PurchasedAtUtc = Now.Date },
            new RecruiterPackagePurchase { Id = 3, RecruiterId = "recruiter", PackageId = 1, PricePaid = 500m, Status = PaymentStatus.Failed, PurchasedAtUtc = Now.Date },
            new RecruiterPackagePurchase { Id = 4, RecruiterId = "recruiter", PackageId = 1, PricePaid = 9999m, Status = PaymentStatus.Paid, PurchasedAtUtc = Now.Date.AddDays(1) });
        context.SystemLogs.AddRange(new SystemLog { Id = 1, EventType = "ACCOUNT_CREATED", CreatedAtUtc = Now },
            new SystemLog { Id = 2, EventType = "OLD_EVENT", CreatedAtUtc = Now.AddMonths(-1) });
        context.BackupRecords.AddRange(new BackupRecord { Id = 1, BackupName = "old", Status = BackupRecordStatus.Completed, CreatedAtUtc = Now.AddDays(-2) },
            new BackupRecord { Id = 2, BackupName = "latest", Status = BackupRecordStatus.Failed, CreatedAtUtc = Now });
        await context.SaveChangesAsync();
    }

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

    private sealed class FixedClock : IClock { public DateTime UtcNow => Now; }

    // Read the public JSON contract independently of PaginatedResult's server-only constructor.
    public sealed class PerformanceResponse
    {
        public int TotalJobs { get; set; }
        public int ExpiredJobs { get; set; }
        public int Applications { get; set; }
        public int SelectedApplications { get; set; }
        public int HiredApplications { get; set; }
        public decimal HiringRate { get; set; }
        public bool ViewTrackingAvailable { get; set; }
        public int? Views { get; set; }
        public decimal? ViewToApplicationRate { get; set; }
        public List<JobApplicationTrendDto> Activity { get; set; } = [];
        public PerformancePage Jobs { get; set; } = new();
    }

    public sealed class PerformancePage
    {
        public List<JobPostingPerformanceItemDto> Items { get; set; } = [];
        public int TotalCount { get; set; }
        public bool HasNextPage { get; set; }
    }

    private sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Request.Headers["X-Test-User"].ToString()),
                new Claim(ClaimTypes.Role, role.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
