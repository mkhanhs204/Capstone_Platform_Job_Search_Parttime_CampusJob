using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Configuration;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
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
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace CampusJob.Integration.Tests;

public class PortfolioIdempotencyHttpMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Key = "Portfolio_Idempotency_Http_MySql_Test_Signing_Key_At_Least_64_Chars";

    [ApplicationMySqlFact]
    public async Task SwaggerAndHttpEndpoints_DeduplicateRepeatedAndConcurrentRequests_RejectPayloadConflicts_AndRespectDeletes()
    {
        var scenario = await database.SeedAsync();
        var storage = new TrackingFileStorage();
        await using var app = await HostAsync(storage);
        using var client = CreateAuthorizedClient(app, scenario.Owner);

        // 1. Swagger document exposes optional Idempotency-Key header & 409 Conflict on both endpoints.
        var swaggerJson = await JsonAsync(await client.GetAsync("/swagger/v1/swagger.json"), HttpStatusCode.OK);
        foreach (var path in new[]
        {
            "/api/job-seekers/me/profile/portfolio-media/links",
            "/api/job-seekers/me/profile/portfolio-media/files"
        })
        {
            var post = swaggerJson.GetProperty("paths").GetProperty(path).GetProperty("post");
            var headerParam = post.GetProperty("parameters").EnumerateArray()
                .Single(p => p.GetProperty("in").GetString() == "header"
                    && p.GetProperty("name").GetString() == "Idempotency-Key");
            Assert.False(headerParam.TryGetProperty("required", out var req) && req.GetBoolean());
            Assert.True(post.GetProperty("responses").TryGetProperty("409", out _));
        }

        // 2. Link idempotency: repeated POST with same key + payload (simulating lost response / retry) returns same mediaId.
        var linkKey = "link-op-" + Guid.NewGuid().ToString("N");
        var firstLink = await PostLinkAsync(client, "https://example.test/portfolio-a", "Project A", linkKey, HttpStatusCode.Created);
        var replayLink = await PostLinkAsync(client, "  https://example.test/portfolio-a ", " Project A ", linkKey, HttpStatusCode.Created);
        Assert.Equal(firstLink.GetProperty("id").GetInt64(), replayLink.GetProperty("id").GetInt64());

        // Same link key with changed URL or caption -> 409 Conflict (2039).
        var conflictUrl = await PostLinkAsync(client, "https://example.test/portfolio-b", "Project A", linkKey, HttpStatusCode.Conflict);
        Assert.Equal(2039, GetErrorCode(conflictUrl));
        var conflictCaption = await PostLinkAsync(client, "https://example.test/portfolio-a", "Changed", linkKey, HttpStatusCode.Conflict);
        Assert.Equal(2039, GetErrorCode(conflictCaption));

        // Different key with same URL creates a distinct item.
        var secondLink = await PostLinkAsync(client, "https://example.test/portfolio-a", "Project A", "link-op-" + Guid.NewGuid().ToString("N"), HttpStatusCode.Created);
        Assert.NotEqual(firstLink.GetProperty("id").GetInt64(), secondLink.GetProperty("id").GetInt64());

        // Backward compatibility: omitting Idempotency-Key still works.
        var legacyLink = await PostLinkAsync(client, "https://example.test/legacy", null, null, HttpStatusCode.Created);
        Assert.True(legacyLink.GetProperty("id").GetInt64() > 0);

        // 3. File upload idempotency: repeated POST with same key + file + caption returns same mediaId without 2nd storage upload.
        var fileKey = "file-op-" + Guid.NewGuid().ToString("N");
        var uploadsBefore = storage.UploadedUrls.Count;
        var firstFile = await PostFileAsync(client, [10, 20, 30, 40], "cert.jpg", "image/jpeg", "IMAGE", "Cert 1", fileKey, HttpStatusCode.Created);
        var replayFile = await PostFileAsync(client, [10, 20, 30, 40], "cert-copy.jpg", "image/jpeg", "IMAGE", " Cert 1 ", fileKey, HttpStatusCode.Created);
        Assert.Equal(firstFile.GetProperty("id").GetInt64(), replayFile.GetProperty("id").GetInt64());
        Assert.Equal(uploadsBefore + 1, storage.UploadedUrls.Count);

        // Same file key with different bytes or caption -> 409 Conflict without touching storage.
        var conflictFile = await PostFileAsync(client, [99, 98, 97], "cert.jpg", "image/jpeg", "IMAGE", "Cert 1", fileKey, HttpStatusCode.Conflict);
        Assert.Equal(2039, GetErrorCode(conflictFile));
        Assert.Equal(uploadsBefore + 1, storage.UploadedUrls.Count);

        // 4. Late retry after delete returns snapshot without recreating deleted row.
        var deleteId = firstFile.GetProperty("id").GetInt64();
        var deleteResp = await client.DeleteAsync($"/api/job-seekers/me/profile/portfolio-media/{deleteId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var lateRetry = await PostFileAsync(client, [10, 20, 30, 40], "cert.jpg", "image/jpeg", "IMAGE", "Cert 1", fileKey, HttpStatusCode.Created);
        Assert.Equal(deleteId, lateRetry.GetProperty("id").GetInt64());

        await using var check = database.Context();
        Assert.False(await check.JobSeekerPortfolioMedia.AnyAsync(m => m.Id == deleteId));
        Assert.Equal(3, await check.JobSeekerPortfolioMedia.CountAsync(m => m.JobSeekerId == scenario.Owner));
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentFileUploadsWithSameIdempotencyKey_CreateSingleRowAndCleanUpLoserUploadOnly()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var storage = new TrackingFileStorage();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var key = "concurrent-file-" + Guid.NewGuid().ToString("N");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var firstHandler = new UploadPortfolioMediaHandler(
            new Actor(scenario.Owner),
            new JobSeekerPortfolioMediaRepository(firstContext),
            storage,
            gate,
            new UploadPortfolioMediaValidator(),
            NullLogger<UploadPortfolioMediaHandler>.Instance);
        var secondHandler = new UploadPortfolioMediaHandler(
            new Actor(scenario.Owner),
            new JobSeekerPortfolioMediaRepository(secondContext),
            storage,
            new EfUnitOfWork(secondContext),
            new UploadPortfolioMediaValidator(),
            NullLogger<UploadPortfolioMediaHandler>.Instance);

        using var s1 = new MemoryStream([1, 2, 3, 4, 5]);
        using var s2 = new MemoryStream([1, 2, 3, 4, 5]);
        var firstTask = firstHandler.HandleAsync(
            new UploadPortfolioMediaCommand(s1, "a.jpg", "image/jpeg", s1.Length, PortfolioMediaType.Image, "Same"),
            key,
            timeout.Token);

        await Task.WhenAny(firstTask, gate.Flushed.Task).WaitAsync(timeout.Token);
        if (firstTask.IsCompleted) await firstTask;
        await gate.Flushed.Task.WaitAsync(timeout.Token);

        // Start second upload before first commits -> both pass pre-upload check & upload before lock.
        var secondTask = secondHandler.HandleAsync(
            new UploadPortfolioMediaCommand(s2, "a.jpg", "image/jpeg", s2.Length, PortfolioMediaType.Image, "Same"),
            key,
            timeout.Token);

        try
        {
            await database.WaitForRowLockAsync(secondContext, timeout.Token);
        }
        finally
        {
            gate.Release.TrySetResult();
            await Task.WhenAll(firstTask, secondTask);
        }

        var r1 = (await firstTask).Value;
        var r2 = (await secondTask).Value;
        Assert.Equal(r1.Id, r2.Id);
        Assert.Equal(r1.MediaUrl, r2.MediaUrl);

        // Both uploaded before lock, and loser cleaned up ONLY its own unreferenced upload.
        Assert.Equal(2, storage.UploadedUrls.Count);
        var deleted = Assert.Single(storage.DeletedUrls);
        Assert.NotEqual(r1.MediaUrl, deleted);

        await using var check = database.Context();
        var item = Assert.Single(await check.JobSeekerPortfolioMedia
            .Where(m => m.JobSeekerId == scenario.Owner)
            .ToArrayAsync(timeout.Token));
        Assert.Equal(r1.Id, item.Id);
    }

    private async Task<WebApplication> HostAsync(IFileStorage storage)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = Key,
            ["Jwt:Issuer"] = "portfolio-idempotency-tests",
            ["Jwt:Audience"] = "portfolio-idempotency-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(JobSeekersController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "CampusJob.API", Version = "v1" });
            options.SchemaFilter<JobSeekerCommandSchemaFilter>();
        });
        builder.Services.AddApplication();
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddScoped(_ => database.Context());
        builder.Services.AddScoped<IJobSeekerRepository, JobSeekerRepository>();
        builder.Services.AddScoped<IJobSeekerPortfolioMediaRepository, JobSeekerPortfolioMediaRepository>();
        builder.Services.AddScoped<IJobSeekerSkillRepository, JobSeekerSkillRepository>();
        builder.Services.AddScoped<IJobSeekerCvRepository, JobSeekerCvRepository>();
        builder.Services.AddScoped<IJobSeekerWorkExperienceRepository, JobSeekerWorkExperienceRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton<IClock, FixedClock>();
        builder.Services.AddSingleton(storage);
        builder.Services.AddSingleton<IProtectedDocumentStorage, DummyProtectedStorage>();
        builder.Services.AddSingleton<ILocationService, DummyLocationService>();

        var app = builder.Build();
        app.UseSwagger();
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
            "portfolio-idempotency-tests",
            "portfolio-idempotency-tests",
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

    private static async Task<JsonElement> PostLinkAsync(
        HttpClient client, string url, string? caption, string? idempotencyKey, HttpStatusCode expected)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/job-seekers/me/profile/portfolio-media/links")
        {
            Content = JsonContent.Create(new { url, caption })
        };
        if (idempotencyKey is not null) req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        using var resp = await client.SendAsync(req);
        return await JsonAsync(resp, expected);
    }

    private static async Task<JsonElement> PostFileAsync(
        HttpClient client, byte[] bytes, string fileName, string contentType,
        string mediaType, string? caption, string? idempotencyKey, HttpStatusCode expected)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(fileContent, "file", fileName);
        form.Add(new StringContent(mediaType), "mediaType");
        if (caption is not null) form.Add(new StringContent(caption), "caption");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/job-seekers/me/profile/portfolio-media/files")
        {
            Content = form
        };
        if (idempotencyKey is not null) req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        using var resp = await client.SendAsync(req);
        return await JsonAsync(resp, expected);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static int GetErrorCode(JsonElement body) =>
        body.TryGetProperty("code", out var lower) ? lower.GetInt32() : body.GetProperty("Code").GetInt32();

    private sealed record Actor(string UserId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => ApplicationMySqlTestDatabase.Now;
    }

    private sealed class TrackingFileStorage : IFileStorage
    {
        public ConcurrentQueue<string> UploadedUrls { get; } = new();
        public ConcurrentQueue<string> DeletedUrls { get; } = new();

        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        {
            var url = "https://cdn.example.test/" + Guid.NewGuid().ToString("N") + ".jpg";
            UploadedUrls.Enqueue(url);
            return Task.FromResult(url);
        }

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
        {
            DeletedUrls.Enqueue(fileUrl);
            return Task.CompletedTask;
        }
    }

    private sealed class DummyProtectedStorage : IProtectedDocumentStorage
    {
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default) =>
            Task.FromResult("https://cdn.example.test/cv.pdf");
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProtectedDocumentAccess("https://cdn.example.test/cv-signed.pdf", DateTime.UtcNow.AddMinutes(5)));
    }

    private sealed class DummyLocationService : ILocationService
    {
        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default) =>
            Task.FromResult<(double Latitude, double Longitude)?>((10.0, 106.0));
        public Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default) =>
            Task.FromResult(0d);
    }

    private sealed class GateUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public bool Pause { get; init; }
        public TaskCompletionSource Flushed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task BeginTransactionAsync(CancellationToken token = default) => inner.BeginTransactionAsync(token);
        public Task BeginReadCommittedTransactionAsync(CancellationToken token = default) => inner.BeginReadCommittedTransactionAsync(token);
        public async Task<int> SaveChangesAsync(CancellationToken token = default)
        {
            var count = await inner.SaveChangesAsync(token);
            Flushed.TrySetResult();
            if (Pause) await Release.Task.WaitAsync(token);
            return count;
        }
        public Task CommitTransactionAsync(CancellationToken token = default) => inner.CommitTransactionAsync(token);
        public Task RollbackTransactionAsync(CancellationToken token = default) => inner.RollbackTransactionAsync(token);
    }
}
