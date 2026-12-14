using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class OfferConflictExpiryHttpMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Key = "Offer_Conflict_Expiry_Http_MySql_Test_Signing_Key_At_Least_64_Chars";

    [ApplicationMySqlFact]
    public async Task PostingExpiresFirst_ActiveShiftKeepsBothActions_ClosureBlocksOnlyConfirmation()
    {
        var clock = new MutableClock(ApplicationMySqlTestDatabase.Now);
        var (owner, a, b) = await SeedOverlappingOffersAsync();
        var cutoff = clock.UtcNow.AddMinutes(30);
        await using (var seed = database.Context())
        {
            var rows = await seed.Applications.Include(x => x.Job).Where(x => x.Id == a || x.Id == b).ToListAsync();
            foreach (var row in rows)
            {
                row.Job.IsHidden = true;
                row.Job.ExpiredAtUtc = cutoff;
            }
            await seed.SaveChangesAsync();
        }
        await using var app = await HostAsync(clock);
        using var client = CreateAuthorizedClient(app, owner);
        async Task<JsonElement> Detail(long id) =>
            await JsonAsync(await client.GetAsync($"/api/offers/{id}"), HttpStatusCode.OK);
        async Task<bool> Expire(long id)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<ExpireJobOfferHandler>();
            return (await handler.HandleAsync(new(id, owner))).Value;
        }

        clock.UtcNow = cutoff.AddSeconds(-1);
        var before = await Detail(a);
        Assert.True(before.GetProperty("canConfirm").GetBoolean());
        Assert.True(before.GetProperty("canDecline").GetBoolean());
        var version = before.GetProperty("impact").GetProperty("impactVersion").GetString();
        clock.UtcNow = cutoff; // Jobs are still OPEN. No cleanup worker has run.
        var inbox = await JsonAsync(await client.GetAsync("/api/offers/my-offers"), HttpStatusCode.OK);
        var card = inbox.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("applicationId").GetInt64() == a);
        foreach (var view in new[] { card, await Detail(a) })
        {
            Assert.True(view.GetProperty("canConfirm").GetBoolean());
            Assert.True(view.GetProperty("canDecline").GetBoolean());
            Assert.False(view.GetProperty("isExpired").GetBoolean());
            Assert.Null(view.GetProperty("confirmBlockedReason").GetString());
            Assert.Equal(cutoff, view.GetProperty("serverTimeUtc").GetDateTime());
            Assert.Equal(cutoff, view.GetProperty("recruitmentExpiresAtUtc").GetDateTime());
            Assert.EndsWith("Z", view.GetProperty("recruitmentExpiresAtUtc").GetString());
            Assert.Equal(ApplicationMySqlTestDatabase.Now.AddHours(12), view.GetProperty("effectiveDeadlineUtc").GetDateTime());
        }
        // A recruiter closing the posting is different from the recruitment deadline passing.
        await using (var editor = database.Context())
        {
            var row = await editor.Applications.Include(x => x.Job).SingleAsync(x => x.Id == a);
            row.Job.Status = JobStatus.Closed;
            await editor.SaveChangesAsync();
        }
        var closed = await Detail(a);
        Assert.Equal("JOB_CLOSED", closed.GetProperty("confirmBlockedReason").GetString());
        Assert.False(closed.GetProperty("canConfirm").GetBoolean());
        Assert.True(closed.GetProperty("canDecline").GetBoolean());
        var refused = await JsonAsync(await client.PostAsJsonAsync($"/api/offers/{a}/confirm",
            new { impactVersion = version }), HttpStatusCode.Conflict);
        Assert.Equal(3035, (refused.TryGetProperty("code", out var code) ? code : refused.GetProperty("Code")).GetInt32());
        Assert.False(await Expire(a));
        await using (var check = database.Context())
        {
            Assert.Equal(ApplicationStatus.Offered, (await check.Applications.FindAsync(a))!.Status);
            Assert.False(await check.NotificationOutboxes.AnyAsync(o => o.ApplicationId == a || o.ApplicationId == b));
        }
        await JsonAsync(await client.PostAsync($"/api/offers/{a}/decline", null), HttpStatusCode.OK);

        clock.UtcNow = ApplicationMySqlTestDatabase.Now.AddHours(1);
        var expired = await Detail(b);
        Assert.Equal("OFFER_EXPIRED", expired.GetProperty("confirmBlockedReason").GetString());
        Assert.False(expired.GetProperty("canConfirm").GetBoolean());
        Assert.False(expired.GetProperty("canDecline").GetBoolean());
        await JsonAsync(await client.PostAsync($"/api/offers/{b}/decline", null), HttpStatusCode.Conflict);
        Assert.True(await Expire(b));
        Assert.False(await Expire(b));
        clock.UtcNow = ApplicationMySqlTestDatabase.Now.AddHours(12);
        Assert.False(await Expire(a));
        await using var final = database.Context();
        Assert.Equal(ApplicationStatus.Declined, (await final.Applications.FindAsync(a))!.Status);
        Assert.Equal(ApplicationStatus.OfferExpired, (await final.Applications.FindAsync(b))!.Status);
        Assert.Equal(1, await final.ApplicationStatusHistories.CountAsync(h => h.ApplicationId == a && h.NewStatus == "DECLINED"));
        Assert.Equal(1, await final.ApplicationStatusHistories.CountAsync(h => h.ApplicationId == b && h.NewStatus == "OFFER_EXPIRED"));
        Assert.Equal(2, await final.NotificationOutboxes.CountAsync(o => o.ApplicationId == b && o.EventType == "APPLICATION_OFFER_EXPIRED"));
    }

    [ApplicationMySqlFact]
    public async Task DetailAndConfirmAtOtherOfferBoundary_ExcludeExpiredOfferAndKeepItForExpiryWorker()
    {
        var clock = new MutableClock(ApplicationMySqlTestDatabase.Now);
        var (owner, offerAId, offerBId) = await SeedOverlappingOffersAsync();
        await using (var editor = database.Context())
        {
            var row = await editor.Applications.Include(x => x.Job).SingleAsync(x => x.Id == offerAId);
            row.Job.ExpiredAtUtc = clock.UtcNow.AddMinutes(30);
            row.Job.Status = JobStatus.Expired;
            await editor.SaveChangesAsync();
        }
        await using var app = await HostAsync(clock);
        using var client = CreateAuthorizedClient(app, owner);

        // Move clock to exact expiry boundary of B while B stays OFFERED in MySQL.
        clock.UtcNow = ApplicationMySqlTestDatabase.Now.AddHours(1);

        var detail = await JsonAsync(await client.GetAsync($"/api/offers/{offerAId}"), HttpStatusCode.OK);
        Assert.True(detail.GetProperty("canConfirm").GetBoolean());
        Assert.True(detail.GetProperty("canDecline").GetBoolean());
        var affected = detail.GetProperty("impact").GetProperty("affectedApplications").EnumerateArray().ToArray();
        Assert.DoesNotContain(affected, item => item.GetProperty("applicationId").GetInt64() == offerBId);
        Assert.Empty(affected);

        var version = detail.GetProperty("impact").GetProperty("impactVersion").GetString();
        Assert.False(string.IsNullOrWhiteSpace(version));

        var confirm = await JsonAsync(
            await client.PostAsJsonAsync($"/api/offers/{offerAId}/confirm", new { impactVersion = version }),
            HttpStatusCode.OK);
        Assert.Equal((int)ApplicationStatus.Confirmed, confirm.GetProperty("status").GetInt32());
        Assert.Empty(confirm.GetProperty("affectedApplicationIds").EnumerateArray());

        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Confirmed, (await check.Applications.FindAsync(offerAId))!.Status);
        var offerB = (await check.Applications.FindAsync(offerBId))!;
        Assert.Equal(ApplicationStatus.Offered, offerB.Status);
        Assert.Null(offerB.RespondedAtUtc);
        Assert.False(await check.ApplicationStatusHistories.AnyAsync(
            h => h.ApplicationId == offerBId && (h.NewStatus == "CANCELLED_CONFLICT" || h.ReasonCode == "AUTO_CANCELLED_CONFLICT")));
        Assert.False(await check.NotificationOutboxes.AnyAsync(
            o => o.ApplicationId == offerBId && o.EventType == "AUTO_CANCELLED_CONFLICT"));
        Assert.Equal(1, await check.ApplicationStatusHistories.CountAsync(h => h.ApplicationId == offerBId));
    }

    [ApplicationMySqlFact]
    public async Task StalePreviewVersion_WhenOtherOfferExpiresBeforeConfirm_Returns409_3030_ThenReloadConfirmsAndWorkerExpiresBOnce()
    {
        var clock = new MutableClock(ApplicationMySqlTestDatabase.Now);
        var (owner, offerAId, offerBId) = await SeedOverlappingOffersAsync();
        await using var app = await HostAsync(clock);
        using var client = CreateAuthorizedClient(app, owner);

        // 1. Open detail while B is still respondable (Now < Now + 1h).
        var initialDetail = await JsonAsync(await client.GetAsync($"/api/offers/{offerAId}"), HttpStatusCode.OK);
        var initialAffected = initialDetail.GetProperty("impact").GetProperty("affectedApplications").EnumerateArray().ToArray();
        Assert.Single(initialAffected);
        Assert.Equal(offerBId, initialAffected[0].GetProperty("applicationId").GetInt64());
        var staleVersion = initialDetail.GetProperty("impact").GetProperty("impactVersion").GetString()!;

        // 2. Clock reaches B's expiry before user clicks Confirm; B is still OFFERED in DB.
        clock.UtcNow = ApplicationMySqlTestDatabase.Now.AddHours(1);

        var conflict = await JsonAsync(
            await client.PostAsJsonAsync($"/api/offers/{offerAId}/confirm", new { impactVersion = staleVersion }),
            HttpStatusCode.Conflict);
        var code = conflict.TryGetProperty("code", out var lower) ? lower.GetInt32() : conflict.GetProperty("Code").GetInt32();
        Assert.Equal(3030, code);

        await using (var midCheck = database.Context())
        {
            Assert.Equal(ApplicationStatus.Offered, (await midCheck.Applications.FindAsync(offerAId))!.Status);
            Assert.Equal(ApplicationStatus.Offered, (await midCheck.Applications.FindAsync(offerBId))!.Status);
            Assert.Equal(1, await midCheck.ApplicationStatusHistories.CountAsync(h => h.ApplicationId == offerAId));
            Assert.Equal(1, await midCheck.ApplicationStatusHistories.CountAsync(h => h.ApplicationId == offerBId));
            Assert.False(await midCheck.NotificationOutboxes.AnyAsync(o => o.ApplicationId == offerAId || o.ApplicationId == offerBId));
        }

        // 3. Reload detail: B is excluded and impactVersion changed.
        var reloadedDetail = await JsonAsync(await client.GetAsync($"/api/offers/{offerAId}"), HttpStatusCode.OK);
        Assert.Empty(reloadedDetail.GetProperty("impact").GetProperty("affectedApplications").EnumerateArray());
        var freshVersion = reloadedDetail.GetProperty("impact").GetProperty("impactVersion").GetString()!;
        Assert.NotEqual(staleVersion, freshVersion);

        // 4. Confirm A with freshVersion -> succeeds without touching B.
        var confirmed = await JsonAsync(
            await client.PostAsJsonAsync($"/api/offers/{offerAId}/confirm", new { impactVersion = freshVersion }),
            HttpStatusCode.OK);
        Assert.Equal((int)ApplicationStatus.Confirmed, confirmed.GetProperty("status").GetInt32());
        Assert.Empty(confirmed.GetProperty("affectedApplicationIds").EnumerateArray());

        await using (var afterConfirm = database.Context())
        {
            Assert.Equal(ApplicationStatus.Confirmed, (await afterConfirm.Applications.FindAsync(offerAId))!.Status);
            Assert.Equal(ApplicationStatus.Offered, (await afterConfirm.Applications.FindAsync(offerBId))!.Status);
            Assert.False(await afterConfirm.ApplicationStatusHistories.AnyAsync(
                h => h.ApplicationId == offerBId && h.NewStatus == "CANCELLED_CONFLICT"));
            Assert.False(await afterConfirm.NotificationOutboxes.AnyAsync(
                o => o.ApplicationId == offerBId && o.EventType == "AUTO_CANCELLED_CONFLICT"));
        }

        // 5. Run expiry flow twice on B -> expires once with single history & notification set.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var expireHandler = scope.ServiceProvider.GetRequiredService<ExpireJobOfferHandler>();
            var outcome = await expireHandler.HandleAsync(new(offerBId, owner));
            Assert.Equal(attempt == 0, outcome.Value);
        }

        await using var finalCheck = database.Context();
        var finalB = (await finalCheck.Applications.FindAsync(offerBId))!;
        Assert.Equal(ApplicationStatus.OfferExpired, finalB.Status);
        Assert.Equal("OFFER_EXPIRED", finalB.StatusReason);
        Assert.Equal(1, await finalCheck.ApplicationStatusHistories.CountAsync(
            h => h.ApplicationId == offerBId && h.NewStatus == "OFFER_EXPIRED"));
        Assert.Equal(2, await finalCheck.NotificationOutboxes.CountAsync(
            o => o.ApplicationId == offerBId && o.EventType == "APPLICATION_OFFER_EXPIRED"));
        var notices = await finalCheck.Notifications.Where(n => n.SourceApplicationId == offerBId &&
            n.NotificationType == "JOB_OFFER_EXPIRED").ToListAsync();
        Assert.Contains(notices, n => n.UserId == owner &&
            System.Text.Json.JsonDocument.Parse(n.Payload!).RootElement.GetProperty("targetUrl").GetString() ==
                $"/applications?tab=applied&applicationId={offerBId}");
        Assert.Contains(notices, n => n.UserId != owner &&
            System.Text.Json.JsonDocument.Parse(n.Payload!).RootElement.GetProperty("targetUrl").GetString() ==
                $"/r/candidate/{finalB.JobId}/{offerBId}");
        Assert.Equal(2, await finalCheck.Notifications.CountAsync(
            n => n.NotificationType == "JOB_OFFER_EXPIRED" &&
                 finalCheck.NotificationOutboxes.Any(o => o.ApplicationId == offerBId && o.RecipientUserId == n.UserId)));
    }

    private async Task<(string Owner, long OfferAId, long OfferBId)> SeedOverlappingOffersAsync()
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        var now = ApplicationMySqlTestDatabase.Now;

        await using var seed = database.Context();
        var offerA = new JobApplication
        {
            JobSeekerId = a.Owner,
            JobId = a.JobId,
            JobTimeSlotId = a.FirstShift,
            OfferedAtUtc = now,
            OfferExpiresAtUtc = now.AddHours(12),
            AppliedAtUtc = now.AddMinutes(-30),
            UpdatedAtUtc = now,
            StatusReason = "RECRUITER_SENT_OFFER"
        };
        offerA.MoveToTestStatus(ApplicationStatus.Offered);
        offerA.ApplicationStatusHistories.Add(new ApplicationStatusHistory
        {
            OldStatus = "PENDING",
            NewStatus = "OFFERED",
            ReasonCode = "RECRUITER_SENT_OFFER",
            CreatedAtUtc = now
        });

        var offerB = new JobApplication
        {
            JobSeekerId = a.Owner,
            JobId = b.JobId,
            JobTimeSlotId = b.FirstShift,
            OfferedAtUtc = now,
            OfferExpiresAtUtc = now.AddHours(1),
            AppliedAtUtc = now.AddMinutes(-20),
            UpdatedAtUtc = now,
            StatusReason = "RECRUITER_SENT_OFFER"
        };
        offerB.MoveToTestStatus(ApplicationStatus.Offered);
        offerB.ApplicationStatusHistories.Add(new ApplicationStatusHistory
        {
            OldStatus = "PENDING",
            NewStatus = "OFFERED",
            ReasonCode = "RECRUITER_SENT_OFFER",
            CreatedAtUtc = now
        });

        seed.Applications.AddRange(offerA, offerB);
        await seed.SaveChangesAsync();
        return (a.Owner, offerA.Id, offerB.Id);
    }

    private async Task<WebApplication> HostAsync(IClock clock)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = Key,
            ["Jwt:Issuer"] = "offer-conflict-tests",
            ["Jwt:Audience"] = "offer-conflict-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(OffersController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddScoped(_ => database.Context());
        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton(clock);
        builder.Services.AddScoped<GetMyJobOffersHandler>();
        builder.Services.AddScoped<GetMyJobOfferDetailHandler>();
        builder.Services.AddScoped<RespondToJobOfferHandler>();
        builder.Services.AddScoped<ExpireJobOfferHandler>();

        var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateAuthorizedClient(WebApplication app, string owner)
    {
        var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var token = new JwtSecurityToken(
            "offer-conflict-tests",
            "offer-conflict-tests",
            TestJwtSessionHelper.CreateClaims(owner, "JOBSEEKER"),
            notBefore: DateTime.UtcNow.AddMinutes(-5),
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
                SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private sealed class MutableClock(DateTime initial) : IClock
    {
        public DateTime UtcNow { get; set; } = initial;
    }
}
