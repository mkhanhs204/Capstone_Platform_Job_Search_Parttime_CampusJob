using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using NetTopologySuite.Geometries;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class MyApplicationHistoryTests : IAsyncLifetime
{
    private const string SigningKey = "ApplicationHistory_Test_Only_Signing_Key_At_Least_64_Characters_Long";
    private static readonly DateTime AppliedAt = new(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly GeometryFactory Geometry = new(new PrecisionModel(), 4326);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = SigningKey,
            ["Jwt:Issuer"] = "history-tests",
            ["Jwt:Audience"] = "history-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(ApplicationsController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        var databaseName = $"application-history-{Guid.NewGuid():N}";
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<ICandidateScoringSettingsRepository, CandidateScoringSettingsRepository>();
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<IJobSeekerCvRepository, JobSeekerCvRepository>();
        builder.Services.AddSingleton<IClock>(new FixedClock());
        builder.Services.AddScoped<IShiftRepository, ShiftRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddScoped<ApplyForShiftValidator>();
        builder.Services.AddScoped<ApplyForShiftHandler>();
        builder.Services.AddScoped<WithdrawApplicationHandler>();
        builder.Services.AddScoped<GetApplicationDetailHandler>();
        builder.Services.AddScoped<GetApplicationCvAccessHandler>();
        builder.Services.AddSingleton<IProtectedDocumentStorage>(_documents);
        builder.Services.AddScoped<GetMyApplicationsHandler>();
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await SeedAsync();
        await SeedDetailDataAsync();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", HttpStatusCode.Forbidden)]
    public async Task History_RequiresAuthenticatedJobSeeker(string? role, HttpStatusCode expected)
    {
        if (role is not null) Authenticate("seeker-a", role);
        using var response = await _client.GetAsync("/api/applications/my-applications");
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task History_RejectsExpiredJwt()
    {
        Authenticate("seeker-a", expired: true);
        using var response = await _client.GetAsync("/api/applications/my-applications");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task HistoryAndDetail_SerializeMySqlOfferTimesWithUtcSuffix()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var application = await context.Applications.SingleAsync(a => a.Id == 5);
        application.OfferedAtUtc = new DateTime(2026, 12, 14, 11, 12, 40, DateTimeKind.Unspecified);
        application.OfferExpiresAtUtc = application.OfferedAtUtc.Value.AddHours(12);
        await context.SaveChangesAsync();

        Authenticate("seeker-a");
        using var page = await GetPageAsync();
        var row = page.RootElement.GetProperty("items").EnumerateArray().Single(a => a.GetProperty("id").GetInt64() == 5);
        using var detail = JsonDocument.Parse(await _client.GetStringAsync("/api/applications/5"));
        Assert.Equal("2026-12-14T23:12:40Z", row.GetProperty("offerExpiresAtUtc").GetString());
        Assert.Equal("2026-12-14T11:12:40Z", detail.RootElement.GetProperty("offeredAtUtc").GetString());
        Assert.Equal("2026-12-14T23:12:40Z", detail.RootElement.GetProperty("offerExpiresAtUtc").GetString());
    }

    [Fact]
    public async Task History_UsesTokenOwnerEvenWhenQueryTriesAnotherAccount()
    {
        Authenticate("seeker-a");
        using var page = await GetPageAsync("?jobSeekerId=seeker-b");
        Assert.Equal(4, page.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(new long[] { 5, 3, 2, 1 }, Ids(page));

        Authenticate("seeker-b");
        using var otherPage = await GetPageAsync("?jobSeekerId=seeker-a");
        Assert.Equal(new long[] { 4 }, Ids(otherPage));
    }

    [Fact]
    public async Task RecruiterContact_IsHiddenUntilTheApplicationIsConfirmedAndScopedToItsOwner()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var updateProfile = new UpdateMyRecruiterProfileHandler(
            new RecruiterRepository(context), new EfUnitOfWork(context), new TestCurrentUser(true, "recruiter"));
        var profile = new UpdateMyRecruiterProfileCommand("Company", "Hanoi", "Campus staffing", null);
        var invalid = await Assert.ThrowsAsync<ValidationException>(() => updateProfile.HandleAsync(
            profile with { ContactPhone = "---", ContactEmail = "invalid" }));
        Assert.Contains(nameof(profile.ContactPhone), invalid.Errors.Keys);
        Assert.Contains(nameof(profile.ContactEmail), invalid.Errors.Keys);

        var saved = (await updateProfile.HandleAsync(
            profile with { ContactPhone = "0912 345 678", ContactEmail = " recruiting@example.test " })).Value;
        Assert.True(saved.HasContactMethod);
        Assert.Equal("0912345678", saved.ContactPhone);
        var olderClientUpdate = (await updateProfile.HandleAsync(profile)).Value;
        Assert.Equal(saved.ContactEmail, olderClientUpdate.ContactEmail);

        Authenticate("seeker-a");
        using var before = await GetPageAsync();
        Assert.All(before.RootElement.GetProperty("items").EnumerateArray(),
            item => Assert.False(item.TryGetProperty("recruiterContact", out _)));
        using var offeredResponse = await _client.GetAsync("/api/applications/5");
        offeredResponse.EnsureSuccessStatusCode();
        using var offered = JsonDocument.Parse(await offeredResponse.Content.ReadAsStringAsync());
        Assert.False(offered.RootElement.TryGetProperty("recruiterContact", out _));

        var application = (await context.Applications.FindAsync(5L))!;
        application.MoveToTestStatus(ApplicationStatus.Confirmed);
        await context.SaveChangesAsync();

        using var after = await GetPageAsync();
        var item = after.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt64() == 5);
        Assert.Equal("0912345678", item.GetProperty("recruiterContact").GetProperty("phoneNumber").GetString());

        using var confirmedResponse = await _client.GetAsync("/api/applications/5");
        confirmedResponse.EnsureSuccessStatusCode();
        using var confirmed = JsonDocument.Parse(await confirmedResponse.Content.ReadAsStringAsync());
        Assert.Equal("recruiting@example.test", confirmed.RootElement.GetProperty("recruiterContact").GetProperty("email").GetString());
        Assert.True(confirmedResponse.Headers.CacheControl?.NoStore);

        Authenticate("seeker-b");
        using var otherResponse = await _client.GetAsync("/api/applications/5");
        Assert.Equal(HttpStatusCode.NotFound, otherResponse.StatusCode);
    }

    [Fact]
    public async Task History_PaginatesWithStableTieBreakerAndFilteredTotal()
    {
        Authenticate("seeker-a");
        using var first = await GetPageAsync("?pageNumber=1&pageSize=2");
        using var second = await GetPageAsync("?pageNumber=2&pageSize=2");
        Assert.Equal(new long[] { 5, 3 }, Ids(first));
        Assert.Equal(new long[] { 2, 1 }, Ids(second));
        Assert.Equal(4, second.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, second.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(second.RootElement.GetProperty("hasPreviousPage").GetBoolean());
        Assert.False(second.RootElement.GetProperty("hasNextPage").GetBoolean());

        using var pending = await GetPageAsync("?status=Pending&pageSize=1");
        Assert.Equal(new long[] { 3 }, Ids(pending));
        Assert.Equal(2, pending.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("?status=Completed", "seeker-a", 0)]
    [InlineData("?pageNumber=20", "seeker-a", 4)]
    [InlineData("", "new-seeker", 0)]
    public async Task History_ReturnsEmptyPageWithAuthoritativeTotal(string query, string owner, int total)
    {
        Authenticate(owner);
        using var page = await GetPageAsync(query);
        Assert.Empty(Ids(page));
        Assert.Equal(total, page.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("?pageNumber=0")]
    [InlineData("?pageNumber=-1")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=51")]
    [InlineData("?pageNumber=2147483647&pageSize=50")]
    public async Task History_RejectsInvalidOrOverflowingPagination(string query)
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/my-applications" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(3017, error.RootElement.GetProperty("Code").GetInt32());
    }

    [Theory]
    [InlineData("?status=999")]
    [InlineData("?status=not-a-status")]
    public async Task History_RejectsInvalidStatus(string query)
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/my-applications" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task History_PreservesHiddenJobSalaryAndExpiredOfferWithoutWriting()
    {
        Authenticate("seeker-a");
        using var page = await GetPageAsync();
        var hiddenJobApplication = page.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt64() == 1);
        Assert.Equal("Hidden job", hiddenJobApplication.GetProperty("jobTitle").GetString());
        Assert.Equal("Company", hiddenJobApplication.GetProperty("companyName").GetString());
        Assert.Equal(25000m, hiddenJobApplication.GetProperty("salary").GetDecimal());
        Assert.Equal(11, hiddenJobApplication.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal(1, hiddenJobApplication.GetProperty("jobId").GetInt64());
        Assert.True(hiddenJobApplication.TryGetProperty("appliedAtUtc", out _));
        Assert.False(hiddenJobApplication.TryGetProperty("cvSnapshotUrl", out _));

        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(ApplicationStatus.Offered, (await context.Applications.FindAsync(5L))!.Status);
        Assert.Equal(5, await context.Applications.CountAsync());
        Assert.Equal(2, await context.ApplicationStatusHistories.CountAsync());
        Assert.Empty(await context.NotificationOutboxes.ToListAsync());
    }

    [Fact]
    public async Task Repository_ReadDoesNotTrackEntities()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var repository = new ApplicationRepository(context);
        var (items, total) = await repository.GetMyApplicationsPagedAsync("seeker-a", null, 1, 20);
        Assert.Equal(4, total);
        Assert.Equal(4, items.Count);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Handler_RejectsMissingIdentityAndUndefinedEnum()
    {
        var unauthenticated = new GetMyApplicationsHandler(null!, new TestCurrentUser(false, "seeker-a"));
        var error = await Assert.ThrowsAsync<AppException>(() => unauthenticated.HandleAsync(new()));
        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);

        var missingIdentity = new GetMyApplicationsHandler(null!, new TestCurrentUser(true, null));
        error = await Assert.ThrowsAsync<AppException>(() => missingIdentity.HandleAsync(new()));
        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);

        var invalidStatus = new GetMyApplicationsHandler(null!, new TestCurrentUser(true, "seeker-a"));
        error = await Assert.ThrowsAsync<AppException>(() => invalidStatus.HandleAsync(new(Status: (ApplicationStatus)999)));
        Assert.Same(ErrorCode.ApplicationHistoryStatusInvalid, error.ErrorCode);
    }

    [Fact]
    public async Task Repository_TranslatesOwnerStatusAndPaginationUsingMySqlProvider()
    {
        var capture = new MySqlReadCapture();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), capture).Options);

        await new ApplicationRepository(context).GetMyApplicationsPagedAsync("seeker-a", ApplicationStatus.Offered, 2, 2);

        Assert.Equal(2, capture.Commands.Count);
        Assert.Contains("COUNT(*)", capture.Commands[0].Sql);
        Assert.All(capture.Commands, command =>
        {
            Assert.Contains("seeker-a", command.Parameters);
            Assert.Contains("OFFERED", command.Parameters);
            Assert.Contains("WHERE", command.Sql);
        });
        var pageSql = capture.Commands[1].Sql;
        Assert.Contains("ORDER BY", pageSql);
        Assert.Contains("`applied_at` DESC", pageSql);
        Assert.Contains("`id` DESC", pageSql);
        Assert.Contains("LIMIT", pageSql);
        Assert.Contains("OFFSET", pageSql);
        Assert.Contains(2, capture.Commands[1].Parameters);
    }

    private void Authenticate(string owner, string role = "JOBSEEKER", bool expired = false)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken("history-tests", "history-tests",
            TestJwtSessionHelper.CreateClaims(owner, role),
            now.AddMinutes(-10), expired ? now.AddMinutes(-2) : now.AddMinutes(5),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }

    private async Task<JsonDocument> GetPageAsync(string query = "")
    {
        using var response = await _client.GetAsync("/api/applications/my-applications" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static long[] Ids(JsonDocument page) => page.RootElement.GetProperty("items")
        .EnumerateArray().Select(item => item.GetProperty("id").GetInt64()).ToArray();

    private async Task SeedAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var recruiter = new Recruiter { Id = "recruiter", CompanyName = "Company", Location = Geometry.CreatePoint(new Coordinate(106, 10)) };
        var category = new Category { Id = 1, Name = "Service" };
        Job CreateJob(long id, bool hidden) => new()
        {
            Id = id, Title = hidden ? "Hidden job" : "Visible job", RecruiterId = recruiter.Id, Recruiter = recruiter,
            CategoryId = 1, Category = category, IsHidden = hidden, Status = hidden ? JobStatus.Closed : JobStatus.Open,
            Location = Geometry.CreatePoint(new Coordinate(106, 10)), Salary = hidden ? 25000m : 30000m
        };
        var jobs = new[] { CreateJob(1, true), CreateJob(2, false) };
        var seekers = new[] { "seeker-a", "seeker-b" }.Select(id => new JobSeeker
        {
            Id = id, User = new User { Id = id, Username = id, Email = id + "@example.test", AccountStatus = AccountStatus.Active },
            Location = Geometry.CreatePoint(new Coordinate(106, 10))
        }).ToArray();
        foreach (var id in new long[] { 1, 2, 3, 4, 5 })
        {
            var job = jobs[id <= 2 ? 0 : 1];
            var shiftId = id <= 2 ? 10 + id : id == 5 ? 22 : 21;
            var shift = context.JobTimeSlots.Local.FirstOrDefault(slot => slot.Id == shiftId) ?? new JobTimeSlot
            {
                Id = shiftId, JobId = job.Id, Job = job, WorkDate = new DateOnly(2026, 11, 3),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 3
            };
            var seeker = seekers[id == 4 ? 1 : 0];
            var application = new ApplicationEntity
            {
                Id = id, JobId = job.Id, Job = job, JobTimeSlotId = shift.Id, JobTimeSlot = shift,
                JobSeekerId = seeker.Id, JobSeeker = seeker,
                AppliedAtUtc = id == 1 ? AppliedAt.AddDays(-1) : id >= 4 ? AppliedAt.AddDays(1) : AppliedAt
            };
            if (id == 2) application.MoveToTestStatus(ApplicationStatus.Rejected);
            if (id == 5)
            {
                application.MoveToTestStatus(ApplicationStatus.Offered);
                application.OfferExpiresAtUtc = AppliedAt.AddHours(12);
            }
            context.Applications.Add(application);
        }
        await context.SaveChangesAsync();
    }

    private sealed record TestCurrentUser(bool IsAuthenticated, string? UserId) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class MySqlReadCapture : DbCommandInterceptor
    {
        public List<(string Sql, object?[] Parameters)> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray()));
            var table = new DataTable();
            if (command.CommandText.Contains("COUNT(*)"))
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(0);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
