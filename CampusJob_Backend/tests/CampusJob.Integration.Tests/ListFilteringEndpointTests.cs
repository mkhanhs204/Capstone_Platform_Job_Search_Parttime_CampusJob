using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.Application;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public class ListFilteringEndpointTests : IAsyncLifetime
{
    private readonly ListFilteringRepositoryTests.CaptureCommand _capture = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(CommunityPostsController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddSingleton<IAIClient, UnusedAiClient>();
        builder.Services.AddScoped(_ => ListFilteringRepositoryTests.CreateContext(_capture));
        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IReportRepository, ReportRepository>();
        builder.Services.AddScoped<IModerationRepository, ModerationRepository>();
        builder.Services.AddScoped<IJobModerationDecisionRepository, JobModerationDecisionRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddCustomAuthorization();

        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("/api/community/posts?type=Tip&authorId=author&isHidden=true&search=tips", "author", "TIP")]
    [InlineData("/api/reports?status=Pending&targetType=Post&reporterId=reporter", "reporter", "POST")]
    [InlineData("/api/moderation/pending-jobs?recruiterId=recruiter&aiModerationStatus=Flagged", "recruiter", "FLAGGED")]
    public async Task Get_ManagerFiltersReachMySqlQuery(string url, string expectedId, string expectedEnum)
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", "MANAGER");

        using var response = await _client.GetAsync(url + "&fromDateUtc=2026-10-01T00:00:00Z&limit=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, _capture.Executions);
        Assert.Contains(expectedId, _capture.Parameters);
        Assert.Contains(expectedEnum, _capture.Parameters);
        Assert.Contains(3, _capture.Parameters);
        Assert.Contains(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), _capture.Parameters);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    public async Task Community_HiddenFilterRejectsPublicCallersBeforeQuerying(string? role)
    {
        if (role is not null)
            _client.DefaultRequestHeaders.Add("X-Test-Role", role);

        using var response = await _client.GetAsync("/api/community/posts?isHidden=true");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, _capture.Executions);
    }

    private sealed class UnusedAiClient : IAIClient
    {
        public Task<AiScreeningResult> ScreenApplicationAsync(
            string cvText, string jobDescription, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Read endpoints must not invoke AI screening.");

        public Task<AiModerationResult> ModerateContentAsync(
            string contentType, string text, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Read endpoints must not invoke AI moderation.");
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "test-user"),
                new Claim(ClaimTypes.Role, role.ToString())
            ], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
