using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Configuration;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MySqlConnector;
using Swashbuckle.AspNetCore.Swagger;

namespace CampusJob.Integration.Tests;

public partial class WorkExperienceEndpointTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Route = "/api/job-seekers/me/profile/work-experiences";
    private const string Key = "WorkExperience_HttpTests_SigningKey_NotARealSecret_1234567890";
    private static readonly DateOnly Start = new(2025, 1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    [ApplicationMySqlFact]
    public async Task HttpCrudPersistsDateMetadataAndRejectsStaleWrites()
    {
        var scenario = await database.SeedAsync();
        await using var app = await HostAsync();
        using var client = Client(app, scenario.Owner);
        using var invalid = await client.PostAsJsonAsync(Route, Payload() with { EndDate = Start });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var missing = await client.PostAsJsonAsync(Route, new { role = "Role", organization = "Org" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        // A forged owner field is ignored: identity comes exclusively from the verified token.
        using var created = await client.PostAsJsonAsync(Route, new { role = "  Barista ", organization = " Cafe ",
            employmentType = 1, startDate = "2025-01-01", isCurrent = true,
            recurringShift = "  Weekends  ", description = " Service ", jobSeekerId = "forged-owner" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var first = (await created.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        Assert.NotNull(created.Headers.Location);
        Assert.Equal($"{Route}/{first.Id}", created.Headers.Location!.AbsolutePath);
        var reloaded = (await client.GetFromJsonAsync<WorkExperienceDto>(created.Headers.Location, Json))!;
        Assert.Equivalent(first, reloaded);
        Assert.Equal("Barista", first.Role);
        Assert.Equal("Weekends", first.RecurringShift);
        Assert.Equal(DateTimeKind.Utc, first.CreatedAtUtc.Kind);
        var page = await client.GetFromJsonAsync<JsonElement>(Route + "?pageNumber=1&pageSize=1");
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(first.Id, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt64());
        using var update = await client.PutAsJsonAsync(Route + "/" + first.Id,
            new UpdateWorkExperienceCommand("Waiter", "Cafe", EmploymentType.FullTime, Start, Start.AddDays(10), false, first.Version));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var second = (await update.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        Assert.NotEqual(first.Version, second.Version);
        Assert.Equal(first.CreatedAtUtc, second.CreatedAtUtc);
        Assert.Equivalent(second, await client.GetFromJsonAsync<WorkExperienceDto>(Route + "/" + first.Id, Json));
        using var staleUpdate = await client.PutAsJsonAsync(Route + "/" + first.Id,
            new UpdateWorkExperienceCommand("Stale", "Org", EmploymentType.Other, Start, null, true, first.Version));
        Assert.Equal(HttpStatusCode.Conflict, staleUpdate.StatusCode);
        using var staleDelete = await client.DeleteAsync($"{Route}/{first.Id}?version={first.Version}");
        Assert.Equal(HttpStatusCode.Conflict, staleDelete.StatusCode);
        using var noVersion = await client.DeleteAsync($"{Route}/{first.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, noVersion.StatusCode);
        using var deleted = await client.DeleteAsync($"{Route}/{first.Id}?version={second.Version}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var afterDelete = await client.GetAsync(Route + "/" + first.Id);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
        await using var context = database.Context();
        Assert.False(await context.JobSeekerWorkExperiences.AnyAsync(e => e.Id == first.Id));
        Assert.Equal(scenario.OriginalCv, (await context.JobSeekerCvs.SingleAsync(e => e.JobSeekerId == scenario.Owner)).FileUrl);
        Assert.False(await context.JobSeekerSchedules.AnyAsync(e => e.JobSeekerId == scenario.Owner));
        Assert.False(await context.Reviews.AnyAsync());
    }

    [ApplicationMySqlTheory]
    [InlineData(null, 401)]
    [InlineData("RECRUITER", 403)]
    [InlineData("MANAGER", 403)]
    [InlineData("ADMIN", 403)]
    [InlineData("JOBSEEKER", 200)]
    public async Task HttpPolicyRestrictsAllRoutesToJobSeeker(string? role, int expected)
    {
        var scenario = await database.SeedAsync();
        await using var app = await HostAsync();
        using var client = Client(app, scenario.Owner, role);
        using var response = await client.GetAsync(Route);
        Assert.Equal(expected, (int)response.StatusCode);
        if (expected == 200) return;
        using var create = await client.PostAsJsonAsync(Route, Payload());
        using var update = await client.PutAsJsonAsync(Route + "/1", new UpdateWorkExperienceCommand("Role", "Org", EmploymentType.Other, Start, null, true, Guid.NewGuid()));
        using var delete = await client.DeleteAsync(Route + "/1?version=" + Guid.NewGuid());
        using var get = await client.GetAsync(Route + "/1");
        Assert.All(new[] { create, update, delete, get }, item => Assert.Equal(expected, (int)item.StatusCode));
    }

    [ApplicationMySqlFact]
    public async Task ForeignExperienceIsNeitherDiscoverableNorMutable()
    {
        var owner = await database.SeedAsync();
        var foreign = await database.SeedAsync();
        await using var app = await HostAsync();
        using var client = Client(app, owner.Owner);
        using var create = await client.PostAsJsonAsync(Route, Payload());
        var item = (await create.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        using var other = Client(app, foreign.Owner);
        using var read = await other.GetAsync(Route + "/" + item.Id);
        using var update = await other.PutAsJsonAsync(Route + "/" + item.Id,
            new UpdateWorkExperienceCommand("Attack", "Org", EmploymentType.Other, Start, null, true, item.Version));
        using var delete = await other.DeleteAsync($"{Route}/{item.Id}?version={item.Version}");
        Assert.All(new[] { read, update, delete }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        var list = await other.GetFromJsonAsync<JsonElement>(Route + "?jobSeekerId=" + owner.Owner);
        Assert.Empty(list.GetProperty("items").EnumerateArray());
        Assert.Equivalent(item, await client.GetFromJsonAsync<WorkExperienceDto>(Route + "/" + item.Id, Json));
    }

    [ApplicationMySqlFact]
    public async Task WorkspacePreviewAndPaginationUsePersistedOwnedExperiencesWithoutPublishingOrChangingSnapshot()
    {
        var scenario = await database.SeedAsync();
        var other = await database.SeedAsync();
        await using var context = database.Context();
        for (var index = 0; index < 6; index++)
            context.JobSeekerWorkExperiences.Add(JobSeekerWorkExperience.Create(scenario.Owner, "Role " + index, "Org",
                EmploymentType.PartTime, Start.AddDays(index), index == 0 ? null : Start.AddYears(1), index == 0, null, null, DateTime.UtcNow));
        context.JobSeekerWorkExperiences.Add(JobSeekerWorkExperience.Create(other.Owner, "Private", "Org", EmploymentType.Other, Start, null, true, null, null, DateTime.UtcNow));
        var application = new CampusJob.Domain.Entities.Application { JobId = scenario.JobId, JobSeekerId = scenario.Owner,
            JobTimeSlotId = scenario.FirstShift, CvSnapshotUrl = scenario.OriginalCv };
        context.Applications.Add(application);
        await context.SaveChangesAsync();
        var user = new User(scenario.Owner);
        var profiles = new JobSeekerRepository(context);
        var workspace = (await new GetMyProfileWorkspaceHandler(user, profiles).HandleAsync(new())).Value;
        var preview = (await new GetMyPublicProfilePreviewHandler(user, profiles).HandleAsync(new())).Value;
        Assert.Equal(6, workspace.WorkExperiences.Count);
        Assert.Equal(6, preview.WorkExperiences.Count);
        Assert.Equal(new[] { "Role 0", "Role 5", "Role 4", "Role 3", "Role 2", "Role 1" }, workspace.WorkExperiences.Select(e => e.Role));
        Assert.Equal(workspace.WorkExperiences.Select(e => e.Id), preview.WorkExperiences.Select(e => e.Id));
        var repo = new JobSeekerWorkExperienceRepository(context);
        var (first, total) = await repo.ListOwnedAsync(scenario.Owner, 1, 2);
        var (second, _) = await repo.ListOwnedAsync(scenario.Owner, 2, 2);
        Assert.Equal(6, total);
        Assert.Equal(workspace.WorkExperiences.Take(4).Select(e => e.Id), first.Concat(second).Select(e => e.Id));
        Assert.Empty((await repo.ListOwnedAsync(scenario.Owner, 99, 2)).Items);
        var item = workspace.WorkExperiences[0];
        await new UpdateWorkExperienceHandler(user, repo, new EfUnitOfWork(context), new Clock(), new()).HandleAsync(item.Id,
            new("Updated experience", "Org", item.EmploymentType, item.StartDate, null, true, item.Version));
        await context.Entry(application).ReloadAsync();
        Assert.Equal(scenario.OriginalCv, application.CvSnapshotUrl);
        Assert.Equal(ProfileVisibility.Hidden, (await context.JobSeekers.FindAsync(scenario.Owner))!.ProfileVisibility);
    }

    [ApplicationMySqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatabaseVersionRejectsAWriterOrDeleteThatReadBeforeAnotherCommit(bool delete)
    {
        var scenario = await database.SeedAsync();
        long id;
        await using (var seed = database.Context())
        {
            var item = JobSeekerWorkExperience.Create(scenario.Owner, "Original", "Org", EmploymentType.Other, Start, null, true, null, null, DateTime.UtcNow);
            seed.JobSeekerWorkExperiences.Add(item);
            await seed.SaveChangesAsync(); id = item.Id;
        }
        await using var winner = database.Context();
        await using var loser = database.Context();
        var first = (await new JobSeekerWorkExperienceRepository(winner).GetOwnedAsync(scenario.Owner, id, true))!;
        var stale = (await new JobSeekerWorkExperienceRepository(loser).GetOwnedAsync(scenario.Owner, id, true))!;
        Assert.Equal(first.Version, stale.Version);
        first.Update("Winner", "Org", EmploymentType.PartTime, Start, null, true, null, null, DateTime.UtcNow);
        await new EfUnitOfWork(winner).SaveChangesAsync();
        if (delete) loser.JobSeekerWorkExperiences.Remove(stale);
        else stale.Update("Loser", "Org", EmploymentType.Other, Start, null, true, null, null, DateTime.UtcNow);
        Assert.Same(ErrorCode.ConcurrencyConflict,
            (await Assert.ThrowsAsync<AppException>(() => new EfUnitOfWork(loser).SaveChangesAsync())).ErrorCode);
        await using var verify = database.Context();
        Assert.Equal("Winner", (await verify.JobSeekerWorkExperiences.FindAsync(id))!.Role);
    }

    [ApplicationMySqlFact]
    public async Task MigrationEnforcesPeriodAndCascadeDeletionInRealMySql()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        var item = JobSeekerWorkExperience.Create(scenario.Owner, "Role", "Org", EmploymentType.Other, Start, null, true, null, null, DateTime.UtcNow);
        context.JobSeekerWorkExperiences.Add(item);
        await context.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<MySqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE jobseeker_work_experiences SET is_current = 0, end_date = {Start.AddDays(-1)} WHERE id = {item.Id}"));
        Assert.Equal(3819, error.Number);
        context.JobSeekers.Remove((await context.JobSeekers.FindAsync(scenario.Owner))!);
        await context.SaveChangesAsync();
        Assert.False(await context.JobSeekerWorkExperiences.AsNoTracking().AnyAsync(e => e.Id == item.Id));
    }

    private async Task<WebApplication> HostAsync(CampusJob.Application.Abstractions.ExternalServices.IWorkExperienceEvidenceStorage? evidenceStorage = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        { ["Jwt:SecretKey"] = Key, ["Jwt:Issuer"] = "work-experience-tests", ["Jwt:Audience"] = "work-experience-tests" });
        builder.Services.AddControllers().AddApplicationPart(typeof(JobSeekerWorkExperiencesController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddSingleton<IClock, Clock>();
        builder.Services.AddApplication();
        builder.Services.AddScoped(_ => database.Context());
        builder.Services.AddScoped<IJobSeekerRepository, JobSeekerRepository>();
        builder.Services.AddScoped<IJobSeekerWorkExperienceRepository, JobSeekerWorkExperienceRepository>();
        builder.Services.AddScoped<IWorkExperienceEvidenceRepository, WorkExperienceEvidenceRepository>();
        builder.Services.AddSingleton<CampusJob.Application.Abstractions.ExternalServices.IWorkExperienceEvidenceStorage>(evidenceStorage ?? _evidenceStorage);
        builder.Services.AddScoped<IJobRepository, JobRepository>();
        builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync();
        return app;
    }
    private static HttpClient Client(WebApplication app, string owner, string? role = "JOBSEEKER")
    {
        var client = new HttpClient { BaseAddress = new(app.Urls.Single()) };
        if (role is not null) client.DefaultRequestHeaders.Authorization = new("Bearer", new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "work-experience-tests", "work-experience-tests", TestJwtSessionHelper.CreateClaims(owner, role),
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(15),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256))));
        return client;
    }
    private static CreateWorkExperienceCommand Payload() => new("Role", "Org", EmploymentType.PartTime, Start, null, true);
    private sealed record User(string UserId) : ICurrentUser
    { public bool IsAuthenticated => true; public string? Email => null; public string? Role => "JOBSEEKER"; }
    private sealed class Clock : IClock { public DateTime UtcNow => DateTime.UtcNow; }
}

public class WorkExperienceOpenApiContractTests
{
    [Fact]
    public async Task SwaggerUsesApplicationCommandsAndExposesFiveOwnedCrudOperations()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(JobSeekerWorkExperiencesController).Assembly);
        builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen(options => options.SchemaFilter<JobSeekerCommandSchemaFilter>());
        await using var app = builder.Build(); app.MapControllers();
        var document = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        const string route = "/api/job-seekers/me/profile/work-experiences";
        var collection = document.Paths[route].Operations;
        var individual = document.Paths[route + "/{id}"].Operations;
        Assert.Equal("CreateWorkExperienceCommand", collection[OperationType.Post].RequestBody.Content["application/json"].Schema.Reference.Id);
        Assert.Equal("UpdateWorkExperienceCommand", individual[OperationType.Put].RequestBody.Content["application/json"].Schema.Reference.Id);
        Assert.Equal(new[] { "employmentType", "isCurrent", "organization", "role", "startDate" },
            document.Components.Schemas["CreateWorkExperienceCommand"].Required.Order());
        Assert.Contains("version", document.Components.Schemas["UpdateWorkExperienceCommand"].Required);
        Assert.Equal(new[] { "pagenumber", "pagesize" }, collection[OperationType.Get].Parameters.Select(p => p.Name.ToLowerInvariant()).Order());
        Assert.Equal(new[] { "id", "version" }, individual[OperationType.Delete].Parameters.Select(p => p.Name.ToLowerInvariant()).Order());
        Assert.Contains("201", collection[OperationType.Post].Responses.Keys);
        Assert.Contains("409", individual[OperationType.Put].Responses.Keys);
        Assert.Contains("204", individual[OperationType.Delete].Responses.Keys);
        var evidencePath = route + "/{experienceId}/evidence";
        var upload = document.Paths[evidencePath].Operations[OperationType.Post];
        Assert.Contains("201", upload.Responses.Keys);
        Assert.Equal(new[] { "file", "version" }, upload.RequestBody.Content["multipart/form-data"].Schema.Properties.Keys.Select(p => p.ToLowerInvariant()).Order());
        Assert.Equal(new[] { "contentType", "id", "originalFileName", "uploadedAtUtc" }, document.Components.Schemas["WorkExperienceEvidenceDto"].Properties.Keys.Order());
        foreach (var schema in new[] { "CreateWorkExperienceCommand", "UpdateWorkExperienceCommand", "WorkExperienceDto", "ProfileWorkExperienceDto" })
            Assert.DoesNotContain(document.Components.Schemas[schema].Properties.Keys,
                field => field.Contains("jobSeekerId", StringComparison.OrdinalIgnoreCase) || field.Contains("userId", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ProductionDiResolvesAllWorkExperienceHandlersAndRepository()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCampusJobServices(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;Uid=test;Pwd=test;" }).Build());
        using var provider = services.BuildServiceProvider(); using var scope = provider.CreateScope();
        foreach (var type in new[] { typeof(CreateWorkExperienceHandler), typeof(UpdateWorkExperienceHandler), typeof(DeleteWorkExperienceHandler),
            typeof(CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperience.GetMyWorkExperienceHandler),
            typeof(CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperiences.GetMyWorkExperiencesHandler), typeof(IJobSeekerWorkExperienceRepository) })
            Assert.NotNull(scope.ServiceProvider.GetRequiredService(type));
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence.UploadWorkExperienceEvidenceHandler>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CampusJob.Application.Features.JobSeekers.Queries.GetWorkExperienceEvidenceAccess.GetWorkExperienceEvidenceAccessHandler>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence.CleanupWorkExperienceEvidenceHandler>());
    }
}
