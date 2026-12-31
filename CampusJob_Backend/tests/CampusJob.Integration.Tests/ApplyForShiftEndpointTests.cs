using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NetTopologySuite.Geometries;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

// HTTP/EF behavior with a save-only test UoW. Real MySQL locking and rollback require the next test commit.
public partial class ApplyForShiftEndpointTests : IAsyncLifetime
{
    private const string Key = "ApplyEndpoint_Tests_Only_Signing_Key_At_Least_64_Characters_Long_2026";
    private static readonly DateTime Now = new(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = Key, ["Jwt:Issuer"] = "apply-tests", ["Jwt:Audience"] = "apply-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(ApplicationsController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        var database = "apply-test-" + Guid.NewGuid().ToString("N");
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(database));
        builder.Services.AddScoped<IApplicationRepository, TestApplicationRepository>();
        builder.Services.AddScoped<ICandidateScoringSettingsRepository, CandidateScoringSettingsRepository>();
        builder.Services.AddScoped<IShiftRepository, ShiftRepository>();
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<TestUnitOfWork>();
        builder.Services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<TestUnitOfWork>());
        builder.Services.AddScoped<IJobSeekerCvRepository, TestCvRepository>();
        builder.Services.AddSingleton<IClock, FixedClock>();
        builder.Services.AddSingleton<IProtectedDocumentStorage>(new CloudinaryProtectedDocumentStorage(
            Options.Create(new CloudinaryCvStorageOptions { CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "test-secret" }), new FixedClock()));
        builder.Services.AddScoped<ApplyForShiftValidator>();
        builder.Services.AddScoped<ApplyForShiftHandler>();
        builder.Services.AddScoped<WithdrawApplicationHandler>();
        builder.Services.AddScoped<GetMyApplicationsHandler>();
        builder.Services.AddScoped<GetApplicationDetailHandler>();
        builder.Services.AddScoped<GetApplicationCvAccessHandler>();
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await SeedAsync();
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
    public async Task Apply_RequiresJobSeekerJwt(string? role, HttpStatusCode expected)
    {
        if (role is not null) Authenticate(role);
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1 });
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(0, await CountApplicationsAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Apply_IgnoresSpoofedIdentityAndCreatesReadablePendingGraph(bool attach)
    {
        Authenticate();
        using var response = await _client.PostAsJsonAsync("/api/applications", new
        {
            jobTimeSlotId = 1, attachCurrentCv = attach, coverNote = "  Submitted cover  ", aiScreeningConsent = true,
            jobSeekerId = "other-user", status = "CONFIRMED", cvSnapshotUrl = "https://untrusted.example/cv.pdf"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = await response.Content.ReadFromJsonAsync<long>();
        Assert.Equal($"/api/applications/{id}", response.Headers.Location!.AbsolutePath, ignoreCase: true);
        using var detail = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var application = await context.Applications.Include(item => item.ApplicationStatusHistories)
            .Include(item => item.AiScreeningTask).SingleAsync();
        Assert.Equal("seeker", application.JobSeekerId);
        Assert.Equal(ApplicationStatus.Pending, application.Status);
        Assert.Equal("Submitted cover", application.CoverLetter);
        Assert.Equal(attach ? CvReference() : null, application.CvSnapshotUrl);
        Assert.Equal("PENDING", Assert.Single(application.ApplicationStatusHistories).NewStatus);
        Assert.Equal(AiScreeningTaskStatus.Pending, application.AiScreeningTask!.Status);
        Assert.NotNull(application.AiConsentAtUtc);
        Assert.Equal(Now, application.AppliedAtUtc);
    }

    [Fact]
    public async Task Apply_DuplicateReturns409WithoutExtraHistoryOrAiTask()
    {
        Authenticate();
        using var first = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1, aiScreeningConsent = true });
        using var duplicate = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1, aiScreeningConsent = true });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var error = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(3020, error.RootElement.GetProperty("Code").GetInt32());
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(1, await context.Applications.CountAsync());
        Assert.Equal(1, await context.ApplicationStatusHistories.CountAsync());
        Assert.Equal(1, await context.AiScreeningTasks.CountAsync());
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending, HttpStatusCode.Created)]
    [InlineData(ApplicationStatus.Offered, HttpStatusCode.Created)]
    [InlineData(ApplicationStatus.Confirmed, HttpStatusCode.Conflict)]
    public async Task Apply_OnlyConfirmedOverlappingShiftBlocksAnotherShiftOfSameJob(ApplicationStatus status, HttpStatusCode expected)
    {
        Authenticate();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var previous = new JobApplication { JobSeekerId = "seeker", JobId = 10, JobTimeSlotId = 1 };
            previous.MoveToTestStatus(status);
            context.Applications.Add(previous);
            await context.SaveChangesAsync();
        }
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 2 });
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.Created ? 2 : 1, await CountApplicationsAsync());
    }

    [Fact]
    public async Task Apply_BackToBackConfirmedShiftDoesNotOverlap()
    {
        Authenticate();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var previous = new JobApplication { JobSeekerId = "seeker", JobId = 10, JobTimeSlotId = 1 };
            previous.MoveToTestStatus(ApplicationStatus.Confirmed);
            context.Applications.Add(previous);
            await context.SaveChangesAsync();
        }
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 3 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Apply_MissingSelectedCvFailsButOptingOutStillWorks()
    {
        Authenticate();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.JobSeekerCvs.Remove(await context.JobSeekerCvs.SingleAsync());
            await context.SaveChangesAsync();
        }
        using var selected = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1, attachCurrentCv = true });
        Assert.Equal(HttpStatusCode.NotFound, selected.StatusCode);
        Assert.Equal(0, await CountApplicationsAsync());
        using var omitted = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1 });
        Assert.Equal(HttpStatusCode.Created, omitted.StatusCode);
    }

    [Fact]
    public async Task Apply_WithoutCriteriaDoesNotQueueAi()
    {
        Authenticate();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.JobCandidateCriteria.RemoveRange(await context.JobCandidateCriteria.ToArrayAsync());
            await context.SaveChangesAsync();
        }
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var check = _app.Services.CreateAsyncScope();
        Assert.Equal(0, await check.ServiceProvider.GetRequiredService<CampusJobDbContext>().AiScreeningTasks.CountAsync());
    }

    [Theory]
    [InlineData(0, 0, 3023)]
    [InlineData(1, 1001, 3024)]
    public async Task Apply_InvalidInputUsesStandardBusinessErrors(long shiftId, int noteLength, int code)
    {
        Authenticate();
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = shiftId, coverNote = new string('x', noteLength) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, error.RootElement.GetProperty("Code").GetInt32());
        Assert.Equal(0, await CountApplicationsAsync());
    }

    private void Authenticate(string role = "JOBSEEKER")
    {
        var token = new JwtSecurityToken("apply-tests", "apply-tests",
            TestJwtSessionHelper.CreateClaims("seeker", role),
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }

    private async Task<int> CountApplicationsAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().Applications.CountAsync();
    }

    private async Task SeedAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var geometry = new GeometryFactory(new PrecisionModel(), 4326);
        var user = new User { Id = "seeker", Username = "seeker", Email = "seeker@example.test", AccountStatus = AccountStatus.Active,
            RoleId = 1, Role = new Role { Id = 1, Name = "JOBSEEKER" } };
        context.JobSeekers.Add(new JobSeeker { Id = user.Id, User = user, Location = geometry.CreatePoint(new Coordinate(106, 10)) });
        context.JobSeekerCvs.Add(new JobSeekerCv { JobSeekerId = user.Id, FileUrl = CvReference() });
        var job = new Job
        {
            Id = 10, Title = "Approved job", Salary = 30000m, Status = JobStatus.Open, AiModerationStatus = JobAiModerationStatus.Approved,
            Location = geometry.CreatePoint(new Coordinate(106, 10)), CategoryId = 1, Category = new Category { Id = 1, Name = "Service" },
            RecruiterId = "recruiter", Recruiter = new Recruiter { Id = "recruiter", Location = geometry.CreatePoint(new Coordinate(106, 10)) }
        };
        job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 1, CriterionName = "Skill" });
        foreach (var (id, start) in new[] { (1L, 8), (2L, 10), (3L, 12) })
            job.JobTimeSlots.Add(new JobTimeSlot { Id = id, JobId = 10, WorkDate = new DateOnly(2026, 11, 3), StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(start + 4), Vacancies = 1 });
        context.Jobs.Add(job);
        await context.SaveChangesAsync();
    }

    private static string CvReference() => "https://res.cloudinary.com/test-cloud/raw/authenticated/campusjob/cvs/" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("seeker"))).ToLowerInvariant() + "/11111111111111111111111111111111.pdf";

    private sealed class FixedClock : IClock { public DateTime UtcNow => Now; }

    private sealed class TestUnitOfWork(CampusJobDbContext context) : IUnitOfWork
    {
        public bool Begun { get; private set; }
        public Task BeginTransactionAsync(CancellationToken cancellationToken) { Begun = true; return Task.CompletedTask; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
        public async Task CommitTransactionAsync(CancellationToken cancellationToken) { await SaveChangesAsync(cancellationToken); Begun = false; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken) { context.ChangeTracker.Clear(); Begun = false; return Task.CompletedTask; }
    }

    private sealed class TestCvRepository(CampusJobDbContext context, TestUnitOfWork unitOfWork) : IJobSeekerCvRepository
    {
        public Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken cancellationToken)
        {
            Assert.True(unitOfWork.Begun);
            return context.JobSeekers.Include(item => item.JobSeekerCv).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        }
        public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void Remove(JobSeekerCv cv) => throw new NotSupportedException();
    }
}
