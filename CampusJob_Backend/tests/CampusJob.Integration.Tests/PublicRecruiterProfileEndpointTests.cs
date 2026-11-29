using System.Net;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;
using CampusJob.Application.Features.Recruiters.Queries.GetPublicRecruiterProfile;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

public sealed class PublicRecruiterProfileEndpointTests : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 11, 29, 5, 0, 0, DateTimeKind.Utc);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(RecruitersController).Assembly).AddControllersAsServices();
        builder.Services.AddAuthentication("Bearer").AddJwtBearer();
        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        var databaseName = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        builder.Services.AddScoped<IJobRepository, JobRepository>();
        builder.Services.AddSingleton<IClock, FixedClock>();
        builder.Services.AddScoped<GetPublicRecruiterProfileHandler>();
        builder.Services.AddTransient(provider => new RecruitersController(
            null!, null!, null!, null!, provider.GetRequiredService<ICurrentUser>()));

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
        _client?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    [Fact]
    public async Task AnonymousProfileCountsAndPagesOnlyActivePublicJobsFromThisRecruiter()
    {
        using var privateProfile = await _client.GetAsync("/api/recruiters/me/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, privateProfile.StatusCode);

        using var response = await _client.GetAsync("/api/recruiters/store/public-profile");
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        using var document = JsonDocument.Parse(json);
        var profile = document.RootElement;
        Assert.Equal(new[] { "activeJobCount", "companyAddress", "companyName", "description", "employerType", "id", "isVerified", "jobs", "latitude", "logoUrl", "longitude", "verificationBadgeLabel", "websiteUrl" },
            profile.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("store", profile.GetProperty("id").GetString());
        Assert.Equal("HOUSEHOLD_STORE", profile.GetProperty("employerType").GetString());
        Assert.True(profile.GetProperty("isVerified").GetBoolean());
        Assert.DoesNotContain("private@campusjob.test", json);
        Assert.DoesNotContain("0901234567", json);

        var jobs = profile.GetProperty("jobs");
        Assert.Equal(7, profile.GetProperty("activeJobCount").GetInt32());
        Assert.Equal(7, jobs.GetProperty("totalCount").GetInt32());
        Assert.Equal(new long[] { 7, 6, 5, 4, 3, 2 }, JobIds(jobs));
        Assert.All(JobStatuses(jobs), status => Assert.Equal(JobStatus.Open, status));
        Assert.True(jobs.GetProperty("hasNextPage").GetBoolean());

        var lastPageJson = await _client.GetStringAsync("/api/recruiters/store/public-profile?page=2147483647");
        using var lastPageDocument = JsonDocument.Parse(lastPageJson);
        var lastPage = lastPageDocument.RootElement.GetProperty("jobs");
        Assert.Equal(2, lastPage.GetProperty("pageNumber").GetInt32());
        Assert.Equal(new long[] { 1 }, JobIds(lastPage));
        Assert.Equal(JobStatus.Open, Assert.Single(JobStatuses(lastPage)));
        Assert.False(lastPage.GetProperty("hasNextPage").GetBoolean());
    }

    [Fact]
    public async Task SelectedCompanyLocationRoundTripsAndFollowsTheSavedAddress()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var handler = new UpdateMyRecruiterProfileHandler(
            new RecruiterRepository(db), new EfUnitOfWork(db), new TestCurrentUser { UserId = "store" });
        var profile = new UpdateMyRecruiterProfileCommand("Store", "144 Xuân Thủy, Hà Nội", null, null);

        var legacy = (await handler.HandleAsync(profile)).Value;
        Assert.Null(legacy.Latitude);
        Assert.Null(legacy.Longitude);
        var invalid = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(profile with { Latitude = 21.0378 }));
        Assert.Contains(nameof(profile.CompanyAddress), invalid.Errors.Keys);

        var saved = (await handler.HandleAsync(profile with { Latitude = 21.0378, Longitude = 105.7828 })).Value;
        Assert.Equal(21.0378, saved.Latitude);
        Assert.Equal(105.7828, saved.Longitude);
        var sameAddress = (await handler.HandleAsync(profile)).Value;
        Assert.Equal(saved.Latitude, sameAddress.Latitude);
        Assert.Equal(saved.Longitude, sameAddress.Longitude);

        using var read = JsonDocument.Parse(await _client.GetStringAsync("/api/recruiters/store/public-profile"));
        Assert.Equal(21.0378, read.RootElement.GetProperty("latitude").GetDouble());
        Assert.Equal(105.7828, read.RootElement.GetProperty("longitude").GetDouble());

        var differentAddress = (await handler.HandleAsync(profile with { CompanyAddress = "Đà Nẵng" })).Value;
        Assert.Null(differentAddress.Latitude);
        Assert.Null(differentAddress.Longitude);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("blocked")]
    public async Task ProfileReturnsNotFoundForUnavailableRecruiter(string recruiterId)
    {
        using var response = await _client.GetAsync($"/api/recruiters/{recruiterId}/public-profile");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static IEnumerable<long> JobIds(JsonElement jobs) =>
        jobs.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt64());

    private static IEnumerable<JobStatus> JobStatuses(JsonElement jobs) =>
        jobs.GetProperty("items").EnumerateArray().Select(item => (JobStatus)item.GetProperty("status").GetInt32());

    private static async Task SeedAsync(CampusJobDbContext db)
    {
        db.Categories.Add(new Category { Id = 23, Name = "Phục vụ" });
        db.Recruiters.AddRange(CreateRecruiter("store"), CreateRecruiter("other"), CreateRecruiter("blocked", AccountStatus.Blocked));
        db.Jobs.AddRange(Enumerable.Range(1, 7).Select(id => CreateJob(id, "store")));
        var draft = CreateJob(8, "store");
        draft.Status = JobStatus.Draft;
        var hidden = CreateJob(9, "store");
        hidden.IsHidden = true;
        hidden.Status = JobStatus.Expired;
        var expired = CreateJob(10, "store");
        expired.ExpiredAtUtc = Now;
        var pending = CreateJob(11, "store");
        pending.Status = JobStatus.Expired;
        pending.AiModerationStatus = JobAiModerationStatus.Pending;
        var pastShift = CreateJob(12, "store");
        pastShift.JobTimeSlots.Single().WorkDate = DateOnly.FromDateTime(Now.AddDays(-1));
        var markedExpired = CreateJob(14, "store");
        markedExpired.Status = JobStatus.Expired;
        var closed = CreateJob(15, "store");
        closed.Status = JobStatus.Closed;
        closed.ExpiredAtUtc = Now.AddDays(-1);
        var filled = CreateJob(16, "store");
        var booking = new CampusJob.Domain.Entities.Application { Id = 1, JobSeekerId = "candidate", JobTimeSlotId = 16 };
        booking.MoveToTestStatus(ApplicationStatus.Confirmed);
        filled.Applications.Add(booking);
        var pastDeadline = CreateJob(17, "store");
        pastDeadline.JobType = JobType.ProjectDeadline;
        pastDeadline.Deadline = Now;
        db.Jobs.AddRange(draft, hidden, expired, pending, pastShift, CreateJob(13, "other"), markedExpired, closed, filled, pastDeadline);
        await db.SaveChangesAsync();

        Job CreateJob(int id, string recruiterId) => new()
        {
            Id = id, RecruiterId = recruiterId, CategoryId = 23, Title = $"Job {id}",
            Location = new Point(105.84, 21.02) { SRID = 4326 }, Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved, CreatedAtUtc = Now.AddMinutes(id), Salary = 32000,
            JobTimeSlots = { new JobTimeSlot { Id = id, WorkDate = DateOnly.FromDateTime(Now.AddDays(3)),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 } }
        };
    }

    private static Recruiter CreateRecruiter(string id, AccountStatus status = AccountStatus.Active) => new()
    {
        Id = id, CompanyName = id, Location = new Point(105.84, 21.02) { SRID = 4326 },
        EmployerType = RecruiterEmployerType.HouseholdStore, VerifiedEmployerType = RecruiterEmployerType.HouseholdStore,
        IsVerified = true, ContactEmail = "private@campusjob.test", ContactPhone = "0901234567",
        User = new User { Id = id, Username = id, Email = $"{id}@campusjob.test", RoleId = 3, AccountStatus = status }
    };

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => Now;
    }
}
