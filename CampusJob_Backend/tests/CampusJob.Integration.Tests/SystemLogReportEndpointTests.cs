using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class SystemLogReportEndpointTests : IAsyncLifetime
{
    private const string Route = "/api/admin/system-reports/system-logs";
    private static readonly DateTime Now = new(2026, 10, 21, 18, 30, 0, DateTimeKind.Utc);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(SystemReportsController).Assembly);
        builder.Services.AddApplication();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        builder.Services.AddScoped<CampusJobDbContext>(_ => new ReportTestDbContext(options));
        builder.Services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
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

    [Fact]
    public async Task LogList_PreservesFiltersAndExclusiveToUtcWithDirectQueryBinding()
    {
        As("ADMIN", "admin");
        var page = await _client.GetFromJsonAsync<SystemLogPageDto>(
            "/api/admin/system-logs?search=%20LOGIN%20&eventType=%20LOGIN_FAILED%20" +
            "&category=Authentication&level=Warning&fromUtc=2026-10-19T17:00:00Z" +
            "&toUtc=2026-10-22T17:00:00Z&afterId=9&limit=1");

        Assert.NotNull(page);
        Assert.Equal(3, Assert.Single(page!.Items).Id);
        Assert.True(page.HasMore);
        Assert.Equal(3, page.NextAfterId);

        var nextPage = await _client.GetFromJsonAsync<SystemLogPageDto>(
            "/api/admin/system-logs?eventType=LOGIN_FAILED&fromUtc=2026-10-19T17:00:00Z" +
            "&toUtc=2026-10-22T17:00:00Z&afterId=3&limit=1");

        Assert.Equal(2, Assert.Single(nextPage!.Items).Id);
        Assert.False(nextPage.HasMore);
        Assert.Null(nextPage.NextAfterId);
    }

    [Theory]
    [InlineData("fromUtc=2026-10-22T17:00:00Z&toUtc=2026-10-22T17:00:00Z", "ToUtc")]
    [InlineData("fromUtc=2026-10-23T17:00:00Z&toUtc=2026-10-22T17:00:00Z", "ToUtc")]
    [InlineData("limit=0", "Limit")]
    [InlineData("limit=101", "Limit")]
    [InlineData("afterId=0", "AfterId")]
    public async Task LogList_InvalidFiltersReturnValidationErrors(string query, string field)
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync("/api/admin/system-logs?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("Errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Access_RequiresAuthenticationAndAdminRole()
    {
        using var unauthenticated = await _client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        foreach (var role in new[] { "MANAGER", "RECRUITER", "JOBSEEKER" })
        {
            As(role, "manager");
            using var forbidden = await _client.GetAsync(Route);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
    }

    [Theory]
    [InlineData("/api/admin/system-reports/system-logs")]
    [InlineData("/api/admin/system-logs")]
    [InlineData("/api/admin/system-logs/3")]
    public async Task Access_RejectsStaleAdminClaimsAndInactiveAccounts(string route)
    {
        As("ADMIN", "manager");
        using var stale = await _client.GetAsync(route);
        await AssertErrorAsync(stale, HttpStatusCode.Forbidden, ErrorCode.AnalyticsForbidden.Code);
        As("ADMIN", "suspended");
        using var inactive = await _client.GetAsync(route);
        await AssertErrorAsync(inactive, HttpStatusCode.Forbidden, ErrorCode.AccountBlockedOrInactive.Code);
        As("ADMIN", "deleted");
        using var missing = await _client.GetAsync(route);
        await AssertErrorAsync(missing, HttpStatusCode.Forbidden, ErrorCode.AnalyticsForbidden.Code);
    }

    [Fact]
    public async Task Report_AggregatesInclusiveVietnamDatesAndFillsMissingDays()
    {
        As("ADMIN", "admin");
        var report = await _client.GetFromJsonAsync<SystemLogReportDto>(
            Route + "?fromDate=2026-10-20&toDate=2026-10-22");

        Assert.NotNull(report);
        Assert.Equal(new DateOnly(2026, 10, 20), report!.FromDate);
        Assert.Equal(new DateOnly(2026, 10, 22), report.ToDate);
        Assert.Equal(Now, report.GeneratedAtUtc);
        Assert.Equal(6, report.TotalEvents);
        Assert.Equal(2, report.FailedLogins);
        Assert.Equal(2, report.ErrorEvents);
        Assert.Equal(1, report.SecurityEvents);
        Assert.Equal(1, report.DataChanges);
        Assert.Equal(3, report.ByCategory.Single(row => row.Name == "Authentication").Count);
        Assert.Equal(6, report.ByCategory.Sum(row => row.Count));
        Assert.Equal(2, report.ByLevel.Single(row => row.Name == "Warning").Count);
        Assert.Equal(1, report.ByLevel.Single(row => row.Name == "Critical").Count);
        Assert.Equal(6, report.ByLevel.Sum(row => row.Count));
        Assert.Equal(new SystemLogReportGroupDto("LOGIN_FAILED", 2), report.TopEventTypes.First());
        Assert.Equal(6, report.TopEventTypes.Sum(row => row.Count));
        Assert.Equal(new[]
        {
            new SystemLogDailyReportDto(new(2026, 10, 20), 2),
            new SystemLogDailyReportDto(new(2026, 10, 21), 0),
            new SystemLogDailyReportDto(new(2026, 10, 22), 4)
        }, report.DailyTrend);

        using var scope = _app.Services.CreateScope();
        Assert.Equal(8, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().SystemLogs.CountAsync());
    }

    [Fact]
    public async Task Report_DefaultsToThirtyDaysEndingTodayInVietnam()
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync(Route);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Asia/Ho_Chi_Minh", json.RootElement.GetProperty("timeZone").GetString());
        Assert.Equal("2026-09-23", json.RootElement.GetProperty("fromDate").GetString());
        Assert.Equal("2026-10-22", json.RootElement.GetProperty("toDate").GetString());
        Assert.Equal(30, json.RootElement.GetProperty("dailyTrend").GetArrayLength());
    }

    [Fact]
    public async Task EmptyPeriod_ReturnsZeroMetricsAndContinuousCharts()
    {
        As("ADMIN", "admin");
        var report = await _client.GetFromJsonAsync<SystemLogReportDto>(
            Route + "?fromDate=2026-01-01&toDate=2026-01-03");
        Assert.NotNull(report);
        Assert.Equal(0, report!.TotalEvents);
        Assert.Equal(0, report.FailedLogins);
        Assert.Equal(0, report.ErrorEvents);
        Assert.Equal(0, report.SecurityEvents);
        Assert.Equal(0, report.DataChanges);
        Assert.Empty(report.TopEventTypes);
        Assert.Equal(4, report.ByCategory.Count);
        Assert.Equal(4, report.ByLevel.Count);
        Assert.All(report.ByCategory.Concat(report.ByLevel), row => Assert.Equal(0, row.Count));
        Assert.Equal(3, report.DailyTrend.Count);
        Assert.All(report.DailyTrend, row => Assert.Equal(0, row.Count));
    }

    [Theory]
    [InlineData("fromDate=invalid", 7302)]
    [InlineData("toDate=invalid", 7302)]
    [InlineData("fromDate=2026-10-22&toDate=2026-10-20", 7302)]
    [InlineData("fromDate=2025-01-01&toDate=2026-10-22", 7302)]
    [InlineData("fromDate=2025-10-21&toDate=2026-10-22", 7302)]
    [InlineData("toDate=2026-10-23", 7303)]
    [InlineData("fromDate=0001-01-01&toDate=0001-01-01", 7302)]
    public async Task InvalidDates_ReturnApplicationErrors(string query, int code)
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync(Route + "?" + query);
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task MaximumPeriod_AcceptsExactly366InclusiveDays()
    {
        As("ADMIN", "admin");
        var report = await _client.GetFromJsonAsync<SystemLogReportDto>(
            Route + "?fromDate=2025-10-22&toDate=2026-10-22");
        Assert.Equal(366, report!.DailyTrend.Count);
        Assert.Equal(new DateOnly(2025, 10, 22), report.DailyTrend.First().Date);
        Assert.Equal(new DateOnly(2026, 10, 22), report.DailyTrend.Last().Date);
    }

    [Fact]
    public async Task EventTypes_ReturnOnlyTheTwentyMostFrequentWithStableTieOrdering()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.SystemLogs.AddRange(Enumerable.Range(0, 25).Select(index => new SystemLog
            {
                EventType = $"EVENT_{index:D2}", CreatedAtUtc = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)
            }));
            await context.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var report = await _client.GetFromJsonAsync<SystemLogReportDto>(
            Route + "?fromDate=2026-01-01&toDate=2026-01-01");
        Assert.Equal(25, report!.TotalEvents);
        Assert.Equal(20, report.TopEventTypes.Count);
        Assert.Equal("EVENT_00", report.TopEventTypes.First().Name);
        Assert.Equal("EVENT_19", report.TopEventTypes.Last().Name);
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, int code)
    {
        Assert.Equal(status, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("Code").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("Detail").GetString()));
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
        context.Roles.AddRange(new Role { Id = 1, Name = "ADMIN" }, new Role { Id = 2, Name = "MANAGER" });
        context.Users.AddRange(new[] { ("admin", 1L), ("manager", 2L), ("suspended", 1L) }
            .Select(row => new User
            {
                Id = row.Item1, Username = row.Item1, Email = row.Item1 + "@test.local", RoleId = row.Item2,
                AccountStatus = row.Item1 == "suspended" ? AccountStatus.Suspended : AccountStatus.Active
            }));
        var start = new DateTime(2026, 10, 19, 17, 0, 0, DateTimeKind.Utc);
        context.SystemLogs.AddRange(
            Log(1, start.AddSeconds(-1), "LOGIN_FAILED", SystemLogCategory.Authentication, SystemLogLevel.Warning),
            Log(2, start, "LOGIN_FAILED", SystemLogCategory.Authentication, SystemLogLevel.Warning),
            Log(3, start.AddHours(6), "LOGIN_FAILED", SystemLogCategory.Authentication, SystemLogLevel.Warning),
            Log(4, start.AddDays(2), "DATA_UPDATED", SystemLogCategory.DataChange, SystemLogLevel.Information),
            Log(5, start.AddDays(2).AddMinutes(10), "SYSTEM_ERROR", SystemLogCategory.System, SystemLogLevel.Error),
            Log(6, start.AddDays(2).AddMinutes(20), "SECURITY_ALERT", SystemLogCategory.Security, SystemLogLevel.Critical),
            Log(7, start.AddDays(2).AddMinutes(30), "LOGIN_SUCCEEDED", SystemLogCategory.Authentication, SystemLogLevel.Information),
            Log(8, start.AddDays(3), "LOGIN_FAILED", SystemLogCategory.Authentication, SystemLogLevel.Warning));
        await context.SaveChangesAsync();
    }

    private static SystemLog Log(long id, DateTime time, string eventType, SystemLogCategory category, SystemLogLevel level) =>
        new() { Id = id, CreatedAtUtc = time, EventType = eventType, Category = category, Level = level };

    private sealed class ReportTestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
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

    private sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, Request.Headers["X-Test-User"].ToString()),
                new Claim(ClaimTypes.Role, role.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
