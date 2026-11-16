using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusJob.API.Configuration;
using CampusJob.API.Controllers;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

// Runs the real controller, JSON formatter, authorization and handlers with isolated persistence.
public partial class JobSeekerCommandBindingTests : IAsyncLifetime
{
    private const string ProfilePath = "/api/job-seekers/me/profile";
    private const string TestUserIdHeader = "X-Test-UserId";
    private const string TestRoleHeader = "X-Test-Role";
    private const string TestAnonymousHeader = "X-Test-Anonymous";
    private readonly InMemoryProfileStore _store = new();
    private readonly InMemoryFileStorage _storage = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private readonly ProfileTestClock _profileClock = new();

    private sealed class ProfileTestClock : IClock
    {
        public DateTime UtcNow => new(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(JobSeekersController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddControllers().AddApplicationPart(typeof(JobSeekersController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options => options.SchemaFilter<JobSeekerCommandSchemaFilter>());
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorization(options => options.AddPolicy("JobSeekerOnly",
            policy => policy.RequireAuthenticatedUser().RequireRole("JOBSEEKER")));

        builder.Services.AddSingleton<IJobSeekerRepository>(_store);
        builder.Services.AddSingleton<IJobSeekerCvRepository>(_store);
        builder.Services.AddSingleton<IJobSeekerPortfolioMediaRepository>(_store);
        builder.Services.AddSingleton<IJobSeekerSkillRepository>(_store);
        builder.Services.AddSingleton<IUnitOfWork>(_store);
        builder.Services.AddSingleton<IClock>(_profileClock);
        builder.Services.AddSingleton<IFileStorage>(_storage);
        builder.Services.AddSingleton<IProtectedDocumentStorage>(_cvStorage);
        builder.Services.AddScoped<GetMyProfileWorkspaceHandler>();
        builder.Services.AddScoped<GetCurrentCvHandler>();
        builder.Services.AddScoped<UploadCvHandler>();
        builder.Services.AddScoped<UploadCvValidator>();
        builder.Services.AddScoped<DeleteCvHandler>();
        builder.Services.AddScoped<GetCurrentCvAccessHandler>();
        builder.Services.AddScoped<GetMyPublicProfilePreviewHandler>();
        builder.Services.AddScoped<GetProfileSkillOptionsHandler>();
        builder.Services.AddScoped<UpdateProfileSkillsHandler>();
        builder.Services.AddScoped<UpdateProfileSkillsValidator>();
        builder.Services.AddScoped<UpdateSelfIntroductionHandler>();
        builder.Services.AddScoped<UpdateSelfIntroductionValidator>();
        builder.Services.AddScoped<AddPortfolioLinkHandler>();
        builder.Services.AddScoped<AddPortfolioLinkValidator>();
        builder.Services.AddScoped<ReorderPortfolioMediaHandler>();
        builder.Services.AddScoped<ReorderPortfolioMediaValidator>();
        builder.Services.AddScoped<UploadPortfolioMediaHandler>();
        builder.Services.AddScoped<UploadPortfolioMediaValidator>();
        builder.Services.AddScoped<DeletePortfolioMediaHandler>();
        builder.Services.AddScoped<DeletePortfolioMediaValidator>();

        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseSwagger();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var addresses = _app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!;
        _client = new HttpClient { BaseAddress = new Uri(Assert.Single(addresses.Addresses)) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    [Fact]
    public async Task SkillOptions_ShouldReturnFullOrderedCatalogueWithoutChangingProfile()
    {
        _store.AvailableSkills.AddRange(
        [
            new Skill { Id = 2, Name = "Teamwork", Description = null },
            new Skill { Id = 1, Name = "Communication", Description = "Communicate clearly" }
        ]);
        _store.Profile.JobSeekerSkills.Add(new JobSeekerSkill { JobSeekerId = "jobseeker-1", SkillId = 2 });

        using var response = await _client.GetAsync(ProfilePath + "/skills/options");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var options = await response.Content.ReadFromJsonAsync<SkillOptionDto[]>();
        Assert.NotNull(options);
        Assert.Equal(new[]
        {
            new SkillOptionDto(1, "Communication", "Communicate clearly"),
            new SkillOptionDto(2, "Teamwork", null)
        }, options);
        Assert.Equal(1, _store.SkillOptionReadCalls);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(2, Assert.Single(_store.Profile.JobSeekerSkills).SkillId);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
    }

    [Fact]
    public async Task SkillOptions_ShouldReturn200AndEmptyArray_WhenCatalogueIsEmpty()
    {
        using var response = await _client.GetAsync(ProfilePath + "/skills/options");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, _store.SkillOptionReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    public async Task SkillOptions_ShouldAuthorizeBeforeReadingCatalogue(
        string header, string value, int expectedStatus)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + "/skills/options");
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        Assert.Equal(0, _store.SkillOptionReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task SkillOptions_ShouldReturn1001_WhenAuthenticatedIdentityHasNoUserId()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + "/skills/options");
        request.Headers.Add(TestUserIdHeader, "none");

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1001, document.RootElement.GetProperty("Code").GetInt32());
        Assert.Equal(0, _store.SkillOptionReadCalls);
    }

    [Fact]
    public async Task Swagger_ShouldDescribeSkillOptionsAsArrayOfSkillOptionDto()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var schema = document.RootElement.GetProperty("paths").GetProperty(ProfilePath + "/skills/options")
            .GetProperty("get").GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");

        Assert.Equal("array", schema.GetProperty("type").GetString());
        Assert.Equal("#/components/schemas/SkillOptionDto", schema.GetProperty("items").GetProperty("$ref").GetString());
    }

    [Fact]
    public async Task Profile_ShouldReturnWorkspaceForCurrentUserWithoutSaving()
    {
        _store.Profile.User = new User { FullName = "Student Name", AvatarUrl = "avatar-url" };
        _store.Profile.Location = new Point(105.8123, 21.0123) { SRID = 4326 };
        _store.Profile.Address = "Hanoi";

        using var response = await _client.GetAsync(ProfilePath + "?userId=another-user");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var workspace = await response.Content.ReadFromJsonAsync<ProfileWorkspaceDto>();
        Assert.NotNull(workspace);
        Assert.Equal("jobseeker-1", workspace.JobSeekerId);
        Assert.Equal("Student Name", workspace.DisplayName);
        Assert.Equal("avatar-url", workspace.AvatarUrl);
        Assert.Equal("Hanoi", workspace.Address);
        Assert.Equal(21.0123, workspace.Location.Latitude, 4);
        Assert.Equal(105.8123, workspace.Location.Longitude, 4);
        Assert.Equal("Existing introduction", workspace.SelfIntroduction);
        Assert.Equal(new long[] { 1, 2 }, workspace.PortfolioMedia.Select(media => media.Id));
        Assert.Empty(workspace.Skills);
        Assert.Null(workspace.CurrentCv);
        Assert.Equal(1, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("jobseeker-missing", 404, 2001, "Job Seeker profile was not found.", 1)]
    [InlineData("none", 401, 1001, "Authentication is required to access this resource.", 0)]
    public async Task Profile_ShouldReturnSharedApplicationErrorThroughMiddleware(
        string userId, int expectedStatus, int expectedCode, string expectedMessage, int expectedReadCalls)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath);
        request.Headers.Add(TestUserIdHeader, userId);

        using var response = await _client.SendAsync(request);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement;
        Assert.Equal(expectedCode, error.GetProperty("Code").GetInt32());
        Assert.Equal(expectedStatus, error.GetProperty("Status").GetInt32());
        Assert.Equal("Application Error", error.GetProperty("Title").GetString());
        Assert.Equal(expectedMessage, error.GetProperty("Detail").GetString());
        Assert.Equal(expectedReadCalls, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    public async Task Profile_ShouldEnforceAuthorizationBeforeRepositoryAccess(
        string header, string value, int expectedStatus)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath);
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("PUT", "/self-introduction", "{}")]
    [InlineData("PUT", "/self-introduction", "{\"other\":null}")]
    [InlineData("POST", "/portfolio-media/links", "{}")]
    [InlineData("POST", "/portfolio-media/links", "{\"caption\":\"Work\"}")]
    [InlineData("PUT", "/portfolio-media/order", "{}")]
    [InlineData("PUT", "/portfolio-media/order", "{\"other\":[]}")]
    [InlineData("PUT", "/self-introduction", "null")]
    [InlineData("POST", "/portfolio-media/links", "null")]
    [InlineData("PUT", "/portfolio-media/order", "null")]
    [InlineData("PUT", "/self-introduction", "{\"selfIntroduction\":123}")]
    [InlineData("POST", "/portfolio-media/links", "{\"url\":{}}")]
    [InlineData("PUT", "/portfolio-media/order", "{\"orderedMediaIds\":\"1,2\"}")]
    public async Task InvalidJsonContract_ShouldReturn400BeforeReadingOrSavingProfile(
        string verb, string path, string json)
    {
        using var response = await SendJsonAsync(verb, path, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
    }

    [Theory]
    [InlineData("{\"selfIntroduction\":null}", null)]
    [InlineData("{\"selfIntroduction\":\"\"}", null)]
    [InlineData("{\"selfIntroduction\":\"   \"}", null)]
    [InlineData("{\"selfIntroduction\":\"  My introduction  \"}", "My introduction")]
    public async Task SelfIntroduction_ShouldBindAndPreserveClearAndTrimBehavior(
        string json, string? expected)
    {
        using var response = await SendJsonAsync("PUT", "/self-introduction", json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SelfIntroductionDto>();
        Assert.NotNull(result);
        Assert.Equal(expected, result.SelfIntroduction);
        Assert.Equal(expected, _store.Profile.SelfIntroduction);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Theory]
    [InlineData("jobseeker-1", 1001, 400, 2010, "Self-introduction cannot exceed 1000 characters.", 0)]
    [InlineData("jobseeker-missing", 1001, 400, 2010, "Self-introduction cannot exceed 1000 characters.", 0)]
    [InlineData("jobseeker-missing", 10, 404, 2001, "Job Seeker profile was not found.", 1)]
    [InlineData("none", 1001, 401, 1001, "Authentication is required to access this resource.", 0)]
    public async Task SelfIntroduction_ShouldReturnFirstApplicableErrorWithoutSaving(
        string userId, int contentLength, int expectedStatus, int expectedCode,
        string expectedMessage, int expectedReadCalls)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/self-introduction")
        {
            Content = JsonContent.Create(new { selfIntroduction = new string('a', contentLength) })
        };
        request.Headers.Add(TestUserIdHeader, userId);

        using var response = await _client.SendAsync(request);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement;
        Assert.Equal(expectedCode, error.GetProperty("Code").GetInt32());
        Assert.Equal(expectedStatus, error.GetProperty("Status").GetInt32());
        Assert.Equal("Application Error", error.GetProperty("Title").GetString());
        Assert.Equal(expectedMessage, error.GetProperty("Detail").GetString());
        Assert.Equal(expectedReadCalls, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task SelfIntroduction_ShouldAccept1000CharactersAfterTrimming(string padding)
    {
        var content = new string('a', JobSeeker.SelfIntroductionMaxLength);
        var json = JsonSerializer.Serialize(new { selfIntroduction = padding + content + padding });

        using var response = await SendJsonAsync("PUT", "/self-introduction", json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SelfIntroductionDto>();
        Assert.NotNull(result);
        Assert.Equal(content, result.SelfIntroduction);
        Assert.Equal(content, _store.Profile.SelfIntroduction);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    public async Task SelfIntroduction_ShouldEnforceAuthorizationBeforeReadingOrSaving(
        string header, string value, int expectedStatus)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/self-introduction")
        {
            Content = JsonContent.Create(new { selfIntroduction = "New introduction" })
        };
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
    }

    [Theory]
    [InlineData("{\"url\":\"https://example.com/work\"}", null)]
    [InlineData("{\"url\":\"  https://example.com/work  \",\"caption\":\"  My work  \"}", "My work")]
    public async Task Link_ShouldBindCommandWithOptionalCaption(string json, string? expectedCaption)
    {
        using var response = await SendJsonAsync("POST", "/portfolio-media/links", json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PortfolioMediaDto>();
        Assert.NotNull(result);
        Assert.Equal("https://example.com/work", result.MediaUrl);
        Assert.Equal(expectedCaption, result.Caption);
        Assert.Equal(PortfolioMediaType.Link, result.MediaType);
        Assert.Equal(3, _store.Profile.JobSeekerPortfolioMedia.Count);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Fact]
    public async Task Reorder_ShouldBindOrderedIdsAndPreserveResponseOrder()
    {
        using var response = await SendJsonAsync("PUT", "/portfolio-media/order",
            "{\"orderedMediaIds\":[2,1]}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PortfolioMediaDto[]>();
        Assert.NotNull(result);
        Assert.Equal(new long[] { 2, 1 }, result.Select(media => media.Id));
        Assert.Equal(new[] { 0, 1 }, result.Select(media => media.DisplayOrder));
        Assert.Equal(1, _store.SaveCalls);
    }

    [Fact]
    public async Task Reorder_ShouldAcceptExplicitEmptyListForEmptyPortfolio()
    {
        _store.Profile.JobSeekerPortfolioMedia.Clear();
        using var response = await SendJsonAsync("PUT", "/portfolio-media/order",
            "{\"orderedMediaIds\":[]}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<PortfolioMediaDto[]>())!);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Theory]
    [InlineData("/self-introduction", "put", "UpdateSelfIntroductionCommand", "selfIntroduction")]
    [InlineData("/portfolio-media/links", "post", "AddPortfolioLinkCommand", "url")]
    [InlineData("/portfolio-media/order", "put", "ReorderPortfolioMediaCommand", "orderedMediaIds")]
    public async Task Swagger_ShouldDescribeCommandAndRequiredProperty(
        string path, string verb, string commandName, string requiredProperty)
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var reference = root.GetProperty("paths").GetProperty(ProfilePath + path)
            .GetProperty(verb).GetProperty("requestBody").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();

        Assert.Equal($"#/components/schemas/{commandName}", reference);
        var required = root.GetProperty("components").GetProperty("schemas")
            .GetProperty(commandName).GetProperty("required").EnumerateArray()
            .Select(property => property.GetString()).ToArray();
        Assert.Contains(requiredProperty, required);
        Assert.DoesNotContain("caption", required);
    }

    [Theory]
    [MemberData(nameof(PortfolioErrorCases))]
    public async Task Portfolio_ShouldReturnApplicationErrorWithoutChangingData(
        string verb, string path, string? json, string userId, int expectedStatus, int expectedCode, int expectedReadCalls)
    {
        using var request = new HttpRequestMessage(new HttpMethod(verb), ProfilePath + path);
        request.Headers.Add(TestUserIdHeader, userId);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _client.SendAsync(request);

        await AssertPortfolioErrorAsync(response, expectedStatus, expectedCode);
        Assert.Equal(expectedReadCalls, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);
        Assert.Equal(new long[] { 1, 2 }, _store.Profile.JobSeekerPortfolioMedia.Select(media => media.Id));
        Assert.Equal(new[] { 0, 1 }, _store.Profile.JobSeekerPortfolioMedia.Select(media => media.DisplayOrder));
    }

    public static IEnumerable<object[]> PortfolioErrorCases()
    {
        const string links = "/portfolio-media/links";
        const string order = "/portfolio-media/order";
        var longCaption = new string('c', 501);
        yield return ["POST", links, JsonSerializer.Serialize(new { url = "   ", caption = longCaption }), "jobseeker-1", 400, 2014, 0];
        yield return ["POST", links, JsonSerializer.Serialize(new { url = new string('a', 501), caption = longCaption }), "jobseeker-1", 400, 2015, 0];
        yield return ["POST", links, JsonSerializer.Serialize(new { url = "ftp://example.com", caption = longCaption }), "jobseeker-1", 400, 2016, 0];
        yield return ["POST", links, JsonSerializer.Serialize(new { url = "https://example.com", caption = longCaption }), "jobseeker-1", 400, 2013, 0];
        yield return ["POST", links, "{\"url\":\"https://example.com\"}", "jobseeker-missing", 404, 2001, 1];
        yield return ["POST", links, "{\"url\":\"   \"}", "none", 401, 1001, 0];
        yield return ["PUT", order, "{\"orderedMediaIds\":[0,0]}", "jobseeker-1", 400, 2012, 0];
        yield return ["PUT", order, "{\"orderedMediaIds\":[1,1]}", "jobseeker-1", 400, 2022, 0];
        yield return ["PUT", order, "{\"orderedMediaIds\":[1,99]}", "jobseeker-1", 400, 2023, 1];
        yield return ["PUT", order, "{\"orderedMediaIds\":[]}", "jobseeker-1", 400, 2023, 1];
        yield return ["PUT", order, "{\"orderedMediaIds\":[2,1]}", "jobseeker-missing", 404, 2001, 1];
        yield return ["PUT", order, "{\"orderedMediaIds\":[0]}", "none", 401, 1001, 0];
        yield return ["DELETE", "/portfolio-media/0", null!, "jobseeker-1", 400, 2012, 0];
        yield return ["DELETE", "/portfolio-media/99", null!, "jobseeker-1", 404, 2011, 1];
        yield return ["DELETE", "/portfolio-media/1", null!, "jobseeker-missing", 404, 2001, 1];
        yield return ["DELETE", "/portfolio-media/0", null!, "none", 401, 1001, 0];
    }

    [Theory]
    [InlineData(0, 2, "text/plain", false, 2017)]
    [InlineData(1, 2, "text/plain", false, 2019)]
    [InlineData(1, 0, null, false, 2020)]
    [InlineData(1, 0, "video/mp4", true, 2020)]
    [InlineData(1, 0, "image/jpeg", true, 2013)]
    public async Task Upload_ShouldValidateMultipartBeforeReadingProfileOrCallingStorage(
        int fileLength, int mediaType, string? contentType, bool longCaption, int expectedCode)
    {
        using var form = PortfolioUploadContent(fileLength, mediaType, contentType,
            longCaption ? new string('c', 501) : null);

        using var response = await _client.PostAsync(ProfilePath + "/portfolio-media/files", form);

        await AssertPortfolioErrorAsync(response, 400, expectedCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);
    }

    [Theory]
    [InlineData("jobseeker-missing", 1, 404, 2001, 1)]
    [InlineData("none", 0, 401, 1001, 0)]
    public async Task Upload_ShouldRequireCurrentProfileBeforeStorage(
        string userId, int fileLength, int expectedStatus, int expectedCode, int expectedReadCalls)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ProfilePath + "/portfolio-media/files")
        {
            Content = PortfolioUploadContent(fileLength, 0, "image/jpeg")
        };
        request.Headers.Add(TestUserIdHeader, userId);

        using var response = await _client.SendAsync(request);

        await AssertPortfolioErrorAsync(response, expectedStatus, expectedCode);
        Assert.Equal(expectedReadCalls, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);
    }

    [Theory]
    [InlineData(0, "image/jpeg")]
    [InlineData(1, "video/mp4")]
    public async Task Upload_ShouldBindMultipartAppendMediaAndSave(int mediaType, string contentType)
    {
        using var form = PortfolioUploadContent(1, mediaType, contentType, "  My portfolio  ");

        using var response = await _client.PostAsync(ProfilePath + "/portfolio-media/files", form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var media = await response.Content.ReadFromJsonAsync<PortfolioMediaDto>();
        Assert.NotNull(media);
        Assert.Equal((PortfolioMediaType)mediaType, media.MediaType);
        Assert.Equal("My portfolio", media.Caption);
        Assert.Equal(_storage.UploadedUrl, media.MediaUrl);
        Assert.Equal(2, media.DisplayOrder);
        Assert.Equal(contentType, _storage.UploadedContentType);
        Assert.StartsWith("portfolio/jobseeker-1/", _storage.UploadedFileName);
        Assert.Equal(3, _store.Profile.JobSeekerPortfolioMedia.Count);
        Assert.Equal(1, _storage.UploadCalls);
        Assert.Equal(1, _store.SaveCalls);
        Assert.Empty(_storage.DeletedUrls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-long")]
    public async Task Upload_ShouldReturn2015AndCleanupInvalidStorageUrl(string storedUrl)
    {
        _storage.UploadedUrl = storedUrl == "too-long" ? "https://cdn.example/" + new string('a', 501) : storedUrl;
        using var form = PortfolioUploadContent(1, 0, "image/jpeg");

        using var response = await _client.PostAsync(ProfilePath + "/portfolio-media/files", form);

        await AssertPortfolioErrorAsync(response, 400, 2015);
        Assert.Equal([_storage.UploadedUrl], _storage.DeletedUrls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(2, _store.Profile.JobSeekerPortfolioMedia.Count);
    }

    [Fact]
    public async Task Upload_ShouldCleanupStoredFileWhenSaveFails()
    {
        _store.SaveException = new InvalidOperationException("Database unavailable");
        using var form = PortfolioUploadContent(1, 0, "image/jpeg");

        using var response = await _client.PostAsync(ProfilePath + "/portfolio-media/files", form);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, _storage.UploadCalls);
        Assert.Equal(1, _store.SaveCalls);
        Assert.Equal([_storage.UploadedUrl], _storage.DeletedUrls);
    }

    [Theory]
    [InlineData(PortfolioMediaType.Image, true)]
    [InlineData(PortfolioMediaType.Video, true)]
    [InlineData(PortfolioMediaType.Link, false)]
    public async Task Delete_ShouldRemoveOwnedMediaAndNormalizeRemainingOrder(
        PortfolioMediaType mediaType, bool deleteStoredFile)
    {
        var media = _store.Profile.JobSeekerPortfolioMedia.First();
        media.MediaType = mediaType;

        using var response = await _client.DeleteAsync(ProfilePath + "/portfolio-media/1");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        var remaining = Assert.Single(_store.Profile.JobSeekerPortfolioMedia);
        Assert.Equal(2, remaining.Id);
        Assert.Equal(0, remaining.DisplayOrder);
        Assert.Equal(1, _store.SaveCalls);
        Assert.Equal(deleteStoredFile ? new[] { media.MediaUrl } : [], _storage.DeletedUrls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    public async Task Portfolio_ShouldAuthorizeAllOperationsBeforeBindingOrDependencies(
        string header, string value, int expectedStatus)
    {
        (HttpMethod Verb, string Path)[] operations =
        [
            (HttpMethod.Post, "/portfolio-media/links"),
            (HttpMethod.Post, "/portfolio-media/files"),
            (HttpMethod.Put, "/portfolio-media/order"),
            (HttpMethod.Delete, "/portfolio-media/1")
        ];
        foreach (var operation in operations)
        {
            using var request = new HttpRequestMessage(operation.Verb, ProfilePath + operation.Path);
            request.Headers.Add(header, value);
            using var response = await _client.SendAsync(request);
            Assert.Equal(expectedStatus, (int)response.StatusCode);
        }

        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);
    }

    private static async Task AssertPortfolioErrorAsync(HttpResponseMessage response, int expectedStatus, int expectedCode)
    {
        Assert.Equal(expectedStatus, (int)response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement;
        Assert.Equal(expectedCode, error.GetProperty("Code").GetInt32());
        Assert.Equal(expectedStatus, error.GetProperty("Status").GetInt32());
        Assert.Equal("Application Error", error.GetProperty("Title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("Detail").GetString()));
    }

    private static MultipartFormDataContent PortfolioUploadContent(
        int fileLength, int mediaType, string? contentType, string? caption = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(new byte[fileLength]);
        if (contentType is not null)
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", mediaType == 1 ? "work.mp4" : "work.jpg");
        form.Add(new StringContent(mediaType.ToString()), "mediaType");
        if (caption is not null)
            form.Add(new StringContent(caption), "caption");
        return form;
    }

    private async Task<HttpResponseMessage> SendJsonAsync(string verb, string path, string json)
    {
        using var request = new HttpRequestMessage(new HttpMethod(verb), ProfilePath + path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        return await _client.SendAsync(request);
    }

    private sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers.ContainsKey(TestAnonymousHeader))
                return Task.FromResult(AuthenticateResult.NoResult());

            var userId = Request.Headers.TryGetValue(TestUserIdHeader, out var requestedUserId)
                ? requestedUserId.ToString()
                : "jobseeker-1";
            var role = Request.Headers.TryGetValue(TestRoleHeader, out var requestedRole)
                ? requestedRole.ToString()
                : "JOBSEEKER";
            List<Claim> claims =
            [
                new Claim(ClaimTypes.Role, role)
            ];
            if (userId != "none")
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class InMemoryProfileStore :
        IJobSeekerRepository, IJobSeekerPortfolioMediaRepository, IJobSeekerSkillRepository, IJobSeekerCvRepository, IUnitOfWork
    {
        public JobSeeker Profile { get; } = new()
        {
            Id = "jobseeker-1",
            SelfIntroduction = "Existing introduction",
            JobSeekerPortfolioMedia = new List<JobSeekerPortfolioMedia>
            {
                new() { Id = 1, MediaType = PortfolioMediaType.Link, MediaUrl = "https://example.com/1", DisplayOrder = 0 },
                new() { Id = 2, MediaType = PortfolioMediaType.Link, MediaUrl = "https://example.com/2", DisplayOrder = 1 }
            }
        };
        public int ReadCalls { get; private set; }
        public int SaveCalls { get; private set; }
        public Exception? SaveException { get; set; }
        public List<Skill> AvailableSkills { get; } = [];
        public int SkillOptionReadCalls { get; private set; }

        public Task<IReadOnlyList<Skill>> GetAvailableSkillsAsync(CancellationToken cancellationToken = default)
        {
            SkillOptionReadCalls++;
            return Task.FromResult<IReadOnlyList<Skill>>(AvailableSkills);
        }

        public Task<IReadOnlyList<Skill>> GetByIdsAsync(
            IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Skill>>(AvailableSkills.Where(skill => skillIds.Contains(skill.Id)).ToList());

        public void Remove(JobSeekerSkill skill) => Profile.JobSeekerSkills.Remove(skill);

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            GetForUpdateAsync(jobSeekerId, cancellationToken);

        public Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            GetForUpdateAsync(jobSeekerId, cancellationToken);

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            return Task.FromResult<JobSeeker?>(jobSeekerId == Profile.Id ? Profile : null);
        }

        public Task<JobSeekerPortfolioIdempotencyRecord?> FindIdempotencyRecordAsync(
            string jobSeekerId,
            PortfolioCreationOperationType operationType,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerPortfolioIdempotencyRecord?>(null);

        public void AddIdempotencyRecord(JobSeekerPortfolioIdempotencyRecord record) { }

        public void Remove(JobSeekerPortfolioMedia portfolioMedia) => Profile.JobSeekerPortfolioMedia.Remove(portfolioMedia);
        public void Remove(JobSeekerCv cv) => Profile.JobSeekerCv = null;

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(jobSeekerId == Profile.Id);

        Task<bool> IJobSeekerPortfolioMediaRepository.ExistsAsync(string jobSeekerId, CancellationToken cancellationToken)
        {
            ReadCalls++;
            return ExistsAsync(jobSeekerId, cancellationToken);
        }

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerPreference?>(null);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeeekId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(Array.Empty<JobSeekerPreferredCategory>());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeSlot>>(Array.Empty<TimeSlot>());

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Array.Empty<JobSeekerSchedule>());

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Array.Empty<JobSeekerSpecificBusyDate>());

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeSlot { Id = 1, StartTime = startTime, EndTime = endTime });

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerSpecificBusyDate?>(null);

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            if (SaveException is null && Profile.JobSeekerCv is { Id: 0 } cv) cv.Id = 100;
            return SaveException is null ? Task.FromResult(1) : Task.FromException<int>(SaveException);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryFileStorage : IFileStorage
    {
        public string UploadedUrl { get; set; } = "https://cdn.example/uploaded";
        public int UploadCalls { get; private set; }
        public string? UploadedContentType { get; private set; }
        public string? UploadedFileName { get; private set; }
        public List<string> DeletedUrls { get; } = [];

        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType,
            CancellationToken cancellationToken = default)
        {
            UploadCalls++;
            UploadedFileName = fileName;
            UploadedContentType = contentType;
            return Task.FromResult(UploadedUrl);
        }

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
        {
            DeletedUrls.Add(fileUrl);
            return Task.CompletedTask;
        }
    }
}
