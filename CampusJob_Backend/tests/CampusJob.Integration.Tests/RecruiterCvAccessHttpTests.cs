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
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Integration.Tests;

public class RecruiterCvAccessHttpTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Key = "MediaFix_HttpTests_SigningKey_NotARealSecret_1234567890";

    [ApplicationMySqlTheory]
    [InlineData(null, 401)]
    [InlineData("JOBSEEKER", 403)]
    [InlineData("MANAGER", 403)]
    [InlineData("ADMIN", 403)]
    [InlineData("FOREIGN_RECRUITER", 403)]
    [InlineData("RECRUITER", 200)]
    public async Task CandidateSnapshotAccessUsesRealHttpAuthorizationAndSignsOnlyForTheOwningRecruiter(string? role, int status)
    {
        var scenario = await database.SeedAsync();
        string recruiter;
        long applicationId;
        await using (var seed = database.Context())
        {
            recruiter = (await seed.Jobs.FindAsync(scenario.JobId))!.RecruiterId;
            var application = new CampusJob.Domain.Entities.Application { JobId = scenario.JobId, JobSeekerId = scenario.Owner,
                JobTimeSlotId = scenario.FirstShift, CvSnapshotUrl = scenario.OriginalCv };
            seed.Applications.Add(application);
            // Current CV changes after submission. Access must still sign the immutable old snapshot.
            (await seed.JobSeekers.Include(p => p.JobSeekerCv).SingleAsync(p => p.Id == scenario.Owner))
                .SetCurrentCv(ApplicationMySqlTestDatabase.Reference(scenario.Owner), "new.pdf", DateTime.UtcNow);
            await seed.SaveChangesAsync();
            applicationId = application.Id;
        }
        await using var app = await HostAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        if (role is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                Token(role == "FOREIGN_RECRUITER" ? "another-recruiter" : recruiter, role == "FOREIGN_RECRUITER" ? "RECRUITER" : role));
        using var response = await client.GetAsync($"/api/Jobs/{scenario.JobId}/applications/{applicationId}/cv/access?download=true");
        Assert.Equal(status, (int)response.StatusCode);
        if (status != 200) { Assert.DoesNotContain("signature", await response.Content.ReadAsStringAsync()); return; }
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var url = new Uri(result.GetProperty("accessUrl").GetString()!);
        Assert.Equal("https", url.Scheme);
        Assert.Equal("api.cloudinary.com", url.Host);
        Assert.Equal("/v1_1/test-cloud/raw/download", url.AbsolutePath);
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.False(string.IsNullOrEmpty(query["signature"]));
        Assert.Equal("authenticated", query["type"]);
        Assert.Equal("true", query["attachment"]);
        Assert.Equal(scenario.OriginalCv.Split("/raw/authenticated/")[1], query["public_id"]);
        Assert.True(result.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow);
        Assert.DoesNotContain("dummy-secret", url.ToString());
    }

    private async Task<WebApplication> HostAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Host.UseDefaultServiceProvider(o => { o.ValidateOnBuild = false; });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        { ["Jwt:SecretKey"] = Key, ["Jwt:Issuer"] = "media-fix-tests", ["Jwt:Audience"] = "media-fix-tests" });
        builder.Services.AddControllers().AddApplicationPart(typeof(JobsController).Assembly).AddControllersAsServices();
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddScoped(_ => database.Context());
        builder.Services.AddScoped<IJobRepository, JobRepository>();
        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<GetRecruiterCandidateCvAccessHandler>();
        builder.Services.AddSingleton<IProtectedDocumentStorage>(new CloudinaryProtectedDocumentStorage(
            Options.Create(new CloudinaryCvStorageOptions { CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "dummy-secret" }), new Clock()));
        // Exercise the actual Jobs controller route and policy; unrelated actions are not invoked here.
        builder.Services.AddTransient(sp => new JobsController(
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!, null!, null!, sp.GetRequiredService<GetRecruiterCandidateCvAccessHandler>()));
        var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync();
        return app;
    }
    private sealed class Clock : IClock { public DateTime UtcNow => DateTime.UtcNow; }
    private static string Token(string owner, string role) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        "media-fix-tests", "media-fix-tests", TestJwtSessionHelper.CreateClaims(owner, role),
        DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(15),
        new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));
}
