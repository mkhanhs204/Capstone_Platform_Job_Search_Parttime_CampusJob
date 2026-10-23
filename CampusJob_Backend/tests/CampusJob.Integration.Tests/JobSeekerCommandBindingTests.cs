using System.Net;
using System.Net.Http.Json;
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
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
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

namespace CampusJob.Integration.Tests;

// Runs the real controller, JSON formatter, authorization and handlers with isolated persistence.
public class JobSeekerCommandBindingTests : IAsyncLifetime
{
    private const string ProfilePath = "/api/job-seekers/me/profile";
    private readonly InMemoryProfileStore _store = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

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
        builder.Services.AddSingleton<IJobSeekerPortfolioMediaRepository>(_store);
        builder.Services.AddSingleton<IUnitOfWork>(_store);
        builder.Services.AddSingleton<IFileStorage, UnusedFileStorage>();
        builder.Services.AddScoped<GetMyProfileWorkspaceHandler>();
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
            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "jobseeker-1"),
                new Claim(ClaimTypes.Role, "JOBSEEKER")
            ], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class InMemoryProfileStore :
        IJobSeekerRepository, IJobSeekerPortfolioMediaRepository, IUnitOfWork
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

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            GetForUpdateAsync(jobSeekerId, cancellationToken);

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            return Task.FromResult<JobSeeker?>(jobSeekerId == Profile.Id ? Profile : null);
        }

        public void Remove(JobSeekerPortfolioMedia portfolioMedia) => Profile.JobSeekerPortfolioMedia.Remove(portfolioMedia);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class UnusedFileStorage : IFileStorage
    {
        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
