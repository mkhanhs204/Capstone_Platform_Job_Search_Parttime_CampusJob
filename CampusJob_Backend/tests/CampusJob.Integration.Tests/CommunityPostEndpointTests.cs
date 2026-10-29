using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.Application;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class CommunityPostEndpointTests : IAsyncLifetime
{
    private readonly AiClientStub _ai = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var databaseName = $"community-posts-{Guid.NewGuid()}";
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(CommunityPostsController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(databaseName));
        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton<IAIClient>(_ai);
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddCustomAuthorization();

        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.Users.AddRange(
                new User { Id = "author", Username = "author-name", FullName = "Post Author", Email = "author@example.test" },
                new User { Id = "reader", Username = "reader-name", Email = "reader@example.test" });
            context.Posts.AddRange(
                new Post { Id = 1, UserId = "author", Content = "Visible post", Type = PostType.Experience },
                new Post { Id = 2, UserId = "author", Content = "Hidden post", Type = PostType.Warning, IsHidden = true },
                new Post { Id = 3, UserId = "reader", Content = "Another visible post", Type = PostType.Tip });
            context.PostLikes.AddRange(
                new PostLike { PostId = 1, UserId = "author" },
                new PostLike { PostId = 1, UserId = "reader" });
            context.PostComments.AddRange(
                new PostComment { Id = 1, PostId = 1, UserId = "reader", Content = "Visible comment" },
                new PostComment { Id = 2, PostId = 1, UserId = "reader", Content = "Deleted comment", IsDeleted = true });
            await context.SaveChangesAsync();
        }

        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task DetailBindsRouteAndReturnsAuthorAndStoredCounts()
    {
        using var response = await _client.GetAsync("/api/community/posts/1?postId=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostItemDto>();
        Assert.Equal(1, post!.Id);
        Assert.Equal("Visible post", post.Content);
        Assert.Equal("author", post.AuthorId);
        Assert.Equal("Post Author", post.AuthorName);
        Assert.Equal(2, post.LikeCount);
        Assert.Equal(1, post.CommentCount);
        Assert.False(post.IsHidden);
        Assert.Equal(0, _ai.Calls);
    }

    [Fact]
    public async Task AuthorNameFallsBackToUsername()
    {
        using var response = await _client.GetAsync("/api/community/posts/3");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostItemDto>();
        Assert.Equal("reader-name", post!.AuthorName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    public async Task HiddenPostIsNotExposedToPublicOrOrdinaryUsers(string? role)
    {
        if (role is not null)
            _client.DefaultRequestHeaders.Add("X-Test-Role", role);

        using var response = await _client.GetAsync("/api/community/posts/2?canManage=true");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Hidden post", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("MANAGER")]
    [InlineData("ADMIN")]
    public async Task ManagersCanInspectHiddenPosts(string role)
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", role);

        using var response = await _client.GetAsync("/api/community/posts/2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostItemDto>();
        Assert.Equal(2, post!.Id);
        Assert.True(post.IsHidden);
        Assert.Equal("author", post.AuthorId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task UnknownPostReturnsNotFound(long id)
    {
        using var response = await _client.GetAsync($"/api/community/posts/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateThenReadUsesAuthenticatedAuthorAndPersistsCleanContent()
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", "JOBSEEKER");

        using var created = await _client.PostAsJsonAsync("/api/community/posts", new
        {
            content = "Chia sẻ kinh nghiệm tìm việc.", type = 1, userId = "reader", isHidden = true
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var result = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = result.RootElement.GetProperty("id").GetInt64();
        using var fetched = await _client.GetAsync($"/api/community/posts/{id}");
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        var post = await fetched.Content.ReadFromJsonAsync<PostItemDto>();
        Assert.Equal("author", post!.AuthorId);
        Assert.False(post.IsHidden);
        Assert.Equal(PostType.Tip, post.Type);
        Assert.Equal("Chia sẻ kinh nghiệm tìm việc.", post.Content);
        Assert.Equal(1, _ai.Calls);
        Assert.Equal(4, await CountPostsAsync());
    }

    [Theory]
    [InlineData("http", 503, 7406)]
    [InlineData("timeout", 503, 7406)]
    [InlineData("json", 503, 7406)]
    [InlineData("invalid", 503, 7406)]
    [InlineData("blocked", 503, 7406)]
    [InlineData("failed", 503, 7406)]
    [InlineData("flagged", 400, 7405)]
    public async Task AiFailuresReturnExpectedStatusAndNeverSavePost(string failure, int status, int code)
    {
        _client.DefaultRequestHeaders.Add("X-Test-Role", "JOBSEEKER");
        _ai.Failure = failure switch
        {
            "http" => new HttpRequestException("Rate limited.", null, HttpStatusCode.TooManyRequests),
            "timeout" => new TaskCanceledException("Provider timeout."),
            "json" => new JsonException("Invalid JSON."),
            "invalid" => new InvalidDataException("Invalid response."),
            _ => null
        };
        _ai.Response = failure switch
        {
            "blocked" => new(AiAnalysisStatus.Blocked, [], "Blocked."),
            "failed" => new(AiAnalysisStatus.Failed, [], "Failed."),
            "flagged" => new(AiAnalysisStatus.Success, [new("SPAM", 95m, "Advertisement")], "Spam."),
            _ => _ai.Response
        };

        using var response = await _client.PostAsJsonAsync("/api/community/posts", new { content = "New post", type = 1 });

        Assert.Equal(status, (int)response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, error.RootElement.GetProperty("Code").GetInt32());
        Assert.Equal(1, _ai.Calls);
        Assert.Equal(3, await CountPostsAsync());
    }

    [Fact]
    public async Task AnonymousCreationDoesNotCallAiOrSave()
    {
        using var response = await _client.PostAsJsonAsync("/api/community/posts", new { content = "New post", type = 1 });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, _ai.Calls);
        Assert.Equal(3, await CountPostsAsync());
    }

    private async Task<int> CountPostsAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().Posts.CountAsync();
    }

    private sealed class AiClientStub : IAIClient
    {
        public int Calls { get; private set; }
        public Exception? Failure { get; set; }
        public AiModerationResult Response { get; set; } = new(AiAnalysisStatus.Success, [], "No violations.");

        public Task<AiModerationResult> ModerateContentAsync(string contentType, string text, CancellationToken cancellationToken = default)
        {
            Assert.Equal("POST", contentType);
            Calls++;
            return Failure is null ? Task.FromResult(Response) : Task.FromException<AiModerationResult>(Failure);
        }

        public Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "author"),
                new Claim(ClaimTypes.Role, role.ToString())
            ], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
