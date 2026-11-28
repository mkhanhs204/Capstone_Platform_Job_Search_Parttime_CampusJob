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
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using NetTopologySuite.Geometries;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class OfferInboxEndpointTests : IAsyncLifetime
{
    private const string Key = "Offer_Inbox_Test_Only_Jwt_Signing_Key_With_At_Least_64_Characters_Long";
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
            ["Jwt:SecretKey"] = Key, ["Jwt:Issuer"] = "offer-tests", ["Jwt:Audience"] = "offer-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(OffersController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        var database = "offer-inbox-" + Guid.NewGuid().ToString("N");
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(database));
        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<GetMyJobOffersHandler>();
        builder.Services.AddScoped<GetMyJobOfferDetailHandler>();
        builder.Services.AddScoped<RespondToJobOfferHandler>();
        builder.Services.AddScoped<IUnitOfWork, CampusJob.Infrastructure.Persistence.Transactions.EfUnitOfWork>();
        builder.Services.AddSingleton<IClock>(new FixedClock());
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await SeedAsync();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync() { _client?.Dispose(); if (_app is not null) await _app.DisposeAsync(); }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", HttpStatusCode.Forbidden)]
    public async Task RequiresAuthenticatedJobSeeker(string? role, HttpStatusCode expected)
    {
        if (role is not null) Authenticate("offer-a", role);
        using var response = await _client.GetAsync("/api/offers/my-offers");
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredJwtIsRejected()
    {
        Authenticate("offer-a", expired: true);
        using var response = await _client.GetAsync("/api/offers/my-offers");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("confirm", null, HttpStatusCode.Unauthorized)]
    [InlineData("decline", null, HttpStatusCode.Unauthorized)]
    [InlineData("confirm", "RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("decline", "RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("confirm", "MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("decline", "MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("confirm", "ADMIN", HttpStatusCode.Forbidden)]
    [InlineData("decline", "ADMIN", HttpStatusCode.Forbidden)]
    public async Task OfferMutationsRequireJobSeekerJwt(string action, string? role, HttpStatusCode expected)
    {
        if (role is not null) Authenticate("offer-a", role);
        using var body = new StringContent("{\"impactVersion\":\"" + new string('a', 64) + "\"}", Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync("/api/offers/1/" + action, body);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("decline")]
    public async Task OfferMutationChecksCurrentDatabaseAccountStatus(string action)
    {
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Users.FindAsync("offer-a"))!.AccountStatus = AccountStatus.Blocked;
            await context.SaveChangesAsync();
        }
        Authenticate("offer-a");
        using var body = new StringContent("{\"impactVersion\":\"" + new string('a', 64) + "\"}", Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync("/api/offers/1/" + action, body);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    [InlineData(AccountStatus.PendingVerification)]
    public async Task ChecksActiveAccountFromDatabaseInsteadOfTrustingOldJwt(AccountStatus status)
    {
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Users.FindAsync("offer-a"))!.AccountStatus = status;
            await context.SaveChangesAsync();
        }
        Authenticate("offer-a");
        using var response = await _client.GetAsync("/api/offers/my-offers");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TokenOwnerControlsInboxAndDirectAssignmentIsNotAnOffer()
    {
        Authenticate("offer-a");
        using var a = await PageAsync("?userId=offer-b&jobSeekerId=offer-b");
        Assert.Equal(10, a.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(new long[] { 13, 1, 2, 7, 12, 5, 11, 10, 9, 8 }, Ids(a));
        Authenticate("offer-b");
        using var b = await PageAsync("?userId=offer-a&jobSeekerId=offer-a");
        Assert.Equal(new long[] { 6 }, Ids(b));
        Assert.True(b.RootElement.GetProperty("items")[0].GetProperty("canConfirm").GetBoolean());
    }

    [Fact]
    public async Task UsesStablePagingFilteredTotalsAndDefaultMetadata()
    {
        Authenticate("offer-a");
        using var first = await PageAsync("?pageSize=2");
        using var second = await PageAsync("?pageSize=2&pageNumber=2");
        Assert.Equal(new long[] { 13, 1 }, Ids(first));
        Assert.Equal(new long[] { 2, 7 }, Ids(second));
        Assert.Equal(5, second.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(second.RootElement.GetProperty("hasPreviousPage").GetBoolean());
        using var offered = await PageAsync("?status=Offered");
        Assert.Equal(new long[] { 13, 1, 7, 9 }, Ids(offered));
        Assert.Equal(4, offered.RootElement.GetProperty("totalCount").GetInt32());
        using var empty = await PageAsync("?pageNumber=999&pageSize=50");
        Assert.Empty(Ids(empty));
        Assert.Equal(10, empty.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("?pageNumber=0")]
    [InlineData("?pageNumber=-1")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=51")]
    [InlineData("?pageNumber=2147483647&pageSize=50")]
    [InlineData("?status=not-a-status")]
    [InlineData("?status=99")]
    public async Task InvalidQueryReturnsBadRequest(string query)
    {
        Authenticate("offer-a");
        using var response = await _client.GetAsync("/api/offers/my-offers" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FlagsRespectDeadlineConflictAndHistoricalOutcomeWithoutLeakingPrivateFields()
    {
        Authenticate("offer-a");
        using var page = await PageAsync();
        var items = page.RootElement.GetProperty("items").EnumerateArray().ToDictionary(item => item.GetProperty("applicationId").GetInt64());
        Assert.True(items[13].GetProperty("canConfirm").GetBoolean()); // Adjacent to confirmed shift, not overlapping.
        Assert.False(items[1].GetProperty("canConfirm").GetBoolean());
        Assert.True(items[1].GetProperty("canDecline").GetBoolean());
        Assert.True(items[1].GetProperty("hasConfirmedShiftConflict").GetBoolean());
        Assert.Equal("Hidden job", items[1].GetProperty("jobTitle").GetString());
        Assert.Equal("Company", items[1].GetProperty("companyName").GetString());
        Assert.Equal(25000m, items[1].GetProperty("salary").GetDecimal());
        Assert.EndsWith("Z", items[1].GetProperty("effectiveDeadlineUtc").GetString());
        Assert.True(items[7].GetProperty("isExpired").GetBoolean());
        Assert.False(items[7].GetProperty("canConfirm").GetBoolean());
        Assert.False(items[9].GetProperty("hasValidOfferTerms").GetBoolean());
        Assert.False(items[9].GetProperty("canDecline").GetBoolean());
        Assert.False(items[5].GetProperty("isExpired").GetBoolean()); // Completed, not an expired offer.
        Assert.False(items[5].GetProperty("canConfirm").GetBoolean());
        foreach (var item in items.Values)
        {
            Assert.False(item.TryGetProperty("cvSnapshotUrl", out _));
            Assert.False(item.TryGetProperty("statusHistory", out _));
            Assert.False(item.TryGetProperty("actorUserId", out _));
        }
        Assert.DoesNotContain("private-reference", page.RootElement.GetRawText());
    }

    [Fact]
    public async Task ReadDoesNotExpireOrWriteHistoryNotificationOrOutbox()
    {
        Authenticate("offer-a");
        using var first = await PageAsync();
        using var repeated = await PageAsync();
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(ApplicationStatus.Offered, (await context.Applications.FindAsync(7L))!.Status);
        Assert.Equal(2, await context.ApplicationStatusHistories.CountAsync());
        Assert.False(await context.Notifications.AnyAsync());
        Assert.False(await context.NotificationOutboxes.AnyAsync());
    }

    private async Task<JsonDocument> PageAsync(string query = "")
    {
        using var response = await _client.GetAsync("/api/offers/my-offers" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(999)]
    public async Task DetailDoesNotExposeForeignOrNeverOfferedApplication(long id)
    {
        Authenticate("offer-a");
        using var response = await _client.GetAsync("/api/offers/" + id);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DetailShowsReadOnlyImpactAndStableVersionWithoutPrivateStorageReferences()
    {
        Authenticate("offer-a");
        using var response = await _client.GetAsync("/api/offers/1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var detail = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var impact = detail.RootElement.GetProperty("impact");
        Assert.Equal(new long[] { 3, 10 }, impact.GetProperty("affectedApplications").EnumerateArray().Select(item => item.GetProperty("applicationId").GetInt64()));
        Assert.Equal(4, impact.GetProperty("blockingConfirmedApplications")[0].GetProperty("applicationId").GetInt64());
        Assert.False(detail.RootElement.GetProperty("canConfirm").GetBoolean());
        Assert.True(detail.RootElement.GetProperty("canDecline").GetBoolean());
        using var again = await _client.GetAsync("/api/offers/1");
        using var repeated = JsonDocument.Parse(await again.Content.ReadAsStringAsync());
        Assert.Equal(impact.GetProperty("impactVersion").GetString(), repeated.RootElement.GetProperty("impact").GetProperty("impactVersion").GetString());
        Assert.DoesNotContain("private-reference", detail.RootElement.GetRawText());
    }
    private static long[] Ids(JsonDocument page) => page.RootElement.GetProperty("items").EnumerateArray()
        .Select(item => item.GetProperty("applicationId").GetInt64()).ToArray();
    private void Authenticate(string owner, string role = "JOBSEEKER", bool expired = false)
    {
        var token = new JwtSecurityToken("offer-tests", "offer-tests",
            TestJwtSessionHelper.CreateClaims(owner, role),
            notBefore: DateTime.UtcNow.AddHours(-2), expires: expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }

    private async Task SeedAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var geometry = new GeometryFactory(new PrecisionModel(), 4326);
        Point Location() => geometry.CreatePoint(new Coordinate(106, 10));
        var seekerRole = new Role { Id = 1, Name = "JOBSEEKER" };
        var recruiterRole = new Role { Id = 2, Name = "RECRUITER" };
        var seekers = new[] { "offer-a", "offer-b" }.Select(id => new JobSeeker
        {
            Id = id, Location = Location(), User = new User { Id = id, Username = id, Email = id + "@example.test", Role = seekerRole, AccountStatus = AccountStatus.Active }
        }).ToArray();
        context.JobSeekers.AddRange(seekers);
        var recruiter = new Recruiter { Id = "recruiter", CompanyName = "Company", Location = Location(),
            User = new User { Id = "recruiter", Username = "recruiter", Email = "r@example.test", Role = recruiterRole, AccountStatus = AccountStatus.Active } };
        var hiddenJob = new Job { Id = 1, Title = "Hidden job", Salary = 25000m, Recruiter = recruiter, RecruiterId = recruiter.Id, Location = Location(), IsHidden = true, Status = JobStatus.Expired };
        var visibleJob = new Job { Id = 2, Title = "Job", Salary = 30000m, Recruiter = recruiter, RecruiterId = recruiter.Id, Location = Location(), Status = JobStatus.Open };
        for (var id = 1; id <= 13; id++)
        {
            var job = id == 1 ? hiddenJob : visibleJob;
            var item = new JobApplication
            {
                Id = id, JobId = job.Id, Job = job, JobSeeker = seekers[id == 6 ? 1 : 0], JobSeekerId = id == 6 ? "offer-b" : "offer-a",
                JobTimeSlotId = id, OfferedAtUtc = Now.AddHours(-1), OfferExpiresAtUtc = Now.AddHours(11), CvSnapshotUrl = "private-reference",
                JobTimeSlot = new JobTimeSlot { Id = id, JobId = job.Id, Job = job, WorkDate = new(2026, 11, 4), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 3 }
            };
            var status = id switch { 2 or 11 => ApplicationStatus.Declined, 3 or 10 => ApplicationStatus.Pending,
                4 or 8 => ApplicationStatus.Confirmed, 5 => ApplicationStatus.Completed, 12 => ApplicationStatus.CancelledConflict, _ => ApplicationStatus.Offered };
            item.MoveToTestStatus(status);
            if (id == 2) { item.OfferedAtUtc = Now.AddHours(-2); item.OfferExpiresAtUtc = Now.AddHours(10); }
            if (id is 3 or 4 or 8 or 9 or 10 or 11) item.OfferedAtUtc = null;
            if (id == 4) { item.JobTimeSlot.StartTime = TimeSpan.FromHours(10); item.JobTimeSlot.EndTime = TimeSpan.FromHours(14); }
            if (id == 5) { item.OfferedAtUtc = Now.AddDays(-4); item.OfferExpiresAtUtc = item.OfferedAtUtc.Value.AddHours(12); item.JobTimeSlot.WorkDate = new(2026, 10, 30); }
            if (id == 7) { item.OfferedAtUtc = Now.AddHours(-3); item.OfferExpiresAtUtc = Now; }
            if (id == 8) item.JobTimeSlot.WorkDate = new(2026, 11, 6);
            if (id == 12) { item.OfferedAtUtc = Now.AddHours(-4); item.OfferExpiresAtUtc = Now.AddHours(8); }
            if (id == 13) { item.JobTimeSlot.StartTime = TimeSpan.FromHours(14); item.JobTimeSlot.EndTime = TimeSpan.FromHours(18); }
            if (id is 8 or 10) item.ApplicationStatusHistories.Add(new ApplicationStatusHistory
            { NewStatus = id == 8 ? "OFFERED" : "PENDING", OldStatus = id == 10 ? "OFFERED" : null, Details = "private-audit" });
            context.Applications.Add(item);
        }
        await context.SaveChangesAsync();
    }

    private sealed class FixedClock : IClock { public DateTime UtcNow => Now; }
}
