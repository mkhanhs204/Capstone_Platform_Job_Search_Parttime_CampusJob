using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CampusJob.API.Controllers;
using CampusJob.API.Middleware;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public class ReviewsEndpointTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private readonly ReviewStore _store = new();

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(ReviewsController).Assembly);
        builder.Services.AddSingleton<IReviewRepository>(_store);
        builder.Services.AddScoped<GetReviewsHandler>();
        builder.Services.AddScoped(sp => new ToggleReviewVisibilityHandler(sp.GetRequiredService<IReviewRepository>(), null!, null!));
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorization();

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
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("JOBSEEKER", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", HttpStatusCode.Forbidden)]
    public async Task Get_RejectsUnauthenticatedAndOtherRoles(string? role, HttpStatusCode expected)
    {
        if (role is not null)
            _client.DefaultRequestHeaders.Add("X-Test-Role", role);

        using var response = await _client.GetAsync("/api/reviews");

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(0, _store.Reads);
    }

    [Fact]
    public async Task Get_ManagerReceivesHiddenReviewsAndCursor()
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", "MANAGER");

        using var response = await _client.GetAsync("/api/reviews?limit=1");
        var body = await response.Content.ReadFromJsonAsync<ReviewsResponseDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        var review = Assert.Single(body!.Items);
        Assert.Equal(42, review.Id);
        Assert.Equal(1, review.Rating);
        Assert.Equal("Needs review", review.Comment);
        Assert.True(review.IsHidden);
        Assert.True(body.HasMore);
        Assert.Equal(42L, body.NextAfterId);
        Assert.Equal(1, _store.Reads);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=51")]
    [InlineData("afterId=0")]
    [InlineData("rating=6")]
    [InlineData("jobId=-1")]
    [InlineData("rating=invalid")]
    [InlineData("isHidden=invalid")]
    public async Task Get_ManagerWithInvalidQueryReceivesBadRequest(string query)
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", "MANAGER");

        using var response = await _client.GetAsync($"/api/reviews?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _store.Reads);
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

    private sealed class ReviewStore : IReviewRepository
    {
        public int Reads { get; private set; }

        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(long? afterId, int take, int? rating,
            bool? isHidden, string? recruiterId, string? jobSeekerId, long? jobId,
            CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<ReviewDto>>([
                new() { Id = 42, Rating = 1, Comment = "Needs review", IsHidden = true },
                new() { Id = 41, Rating = 5 }
            ]);
        }
    }
}
