using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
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
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.Swagger;

namespace CampusJob.Integration.Tests;

public sealed class BackupHistoryEndpointTests : IAsyncLifetime
{
    // MySQL DATETIME materializes without a DateTimeKind, but these values represent UTC.
    private static readonly DateTime Start = new(2026, 10, 22, 0, 0, 0, DateTimeKind.Unspecified);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(BackupsController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddApplication();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        builder.Services.AddScoped<CampusJobDbContext>(_ => new HistoryTestDbContext(options));
        builder.Services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton<TestBackupEngine>();
        builder.Services.AddSingleton<IDatabaseBackupEngine>(provider => provider.GetRequiredService<TestBackupEngine>());
        builder.Services.AddSingleton<TestRestoreEngine>();
        builder.Services.AddSingleton<IDatabaseRestoreEngine>(provider => provider.GetRequiredService<TestRestoreEngine>());
        builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddCustomAuthorization();

        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        using (var scope = _app.Services.CreateScope())
            await SeedAsync(scope.ServiceProvider.GetRequiredService<CampusJobDbContext>());
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("/api/admin/backups")]
    [InlineData("/api/admin/backups/summary")]
    [InlineData("/api/admin/backups/3")]
    [InlineData("/api/admin/restores")]
    [InlineData("/api/admin/restores/3")]
    public async Task Access_RequiresAuthenticationAndAdminRole(string route)
    {
        using var anonymous = await _client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        foreach (var role in new[] { "MANAGER", "RECRUITER", "JOBSEEKER" })
        {
            As(role, "admin");
            using var forbidden = await _client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
    }

    [Theory]
    [InlineData("manager")]
    [InlineData("suspended")]
    [InlineData("missing-user")]
    public async Task Access_ChecksCurrentAccountInsteadOfTrustingStaleAdminClaims(string userId)
    {
        As("ADMIN", userId);
        foreach (var route in new[]
                 { "/api/admin/backups", "/api/admin/backups/summary", "/api/admin/backups/3", "/api/admin/restores", "/api/admin/restores/3" })
        {
            using var response = await _client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            if (userId == "suspended")
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal(ErrorCode.AccountBlockedOrInactive.Code, json.RootElement.GetProperty("Code").GetInt32());
            }
        }
    }

    [Fact]
    public async Task Summary_UsesAllHistoryAndOrdersLatestByTimestampWithoutLeakingStorageKeys()
    {
        As("ADMIN", "admin");
        var page = await _client.GetFromJsonAsync<HistoryPageDto<BackupHistoryDto>>("/api/admin/backups?limit=1");
        Assert.Equal(9, Assert.Single(page!.Items).Id);
        using var response = await _client.GetAsync("/api/admin/backups/summary");
        response.EnsureSuccessStatusCode();
        Assert.Equal(true, response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("storageKey", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("executionToken", body, StringComparison.OrdinalIgnoreCase);
        var summary = await response.Content.ReadFromJsonAsync<BackupSummaryDto>();
        Assert.Equal(9, summary!.TotalBackups);
        Assert.Equal(6, summary.CompletedBackups);
        Assert.Equal(1, summary.PendingBackups);
        Assert.True(summary.HasRunningOperations);
        Assert.Equal(5, summary.LatestBackup!.Id);
        Assert.Equal(5, summary.LatestRestore!.Id);
        Assert.Equal(TimeSpan.Zero, summary.LatestBackup.CreatedAtUtc.Offset);
        Assert.Equal(TimeSpan.Zero, summary.LatestRestore.RequestedAtUtc.Offset);
        Assert.Equal("Daily base", summary.LatestRestore.BackupName);
        Assert.Equal(TimeSpan.Zero, summary.GeneratedAtUtc.Offset);
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(9, await db.BackupRecords.CountAsync());
        Assert.Equal(8, await db.RestoreHistories.CountAsync());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Summary_RunningFlagIncludesQueuedOperationsOutsideTheFirstPage(bool backupQueued, bool restoreQueued)
    {
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var backup = await db.BackupRecords.SingleAsync(row => row.Id == 7);
            backup.Status = backupQueued ? BackupRecordStatus.Queued : BackupRecordStatus.Completed;
            var restore = await db.RestoreHistories.SingleAsync(row => row.Id == 7);
            restore.Status = restoreQueued ? RestoreHistoryStatus.Queued : RestoreHistoryStatus.Completed;
            await db.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var summary = await _client.GetFromJsonAsync<BackupSummaryDto>("/api/admin/backups/summary");
        Assert.Equal(backupQueued || restoreQueued, summary!.HasRunningOperations);
        Assert.Equal(backupQueued ? 1 : 0, summary.PendingBackups);
    }

    [Fact]
    public async Task Summary_EmptyHistoryReturnsZeroCountsAndNullLatestRecords()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            db.RestoreHistories.RemoveRange(await db.RestoreHistories.ToListAsync());
            db.BackupRecords.RemoveRange(await db.BackupRecords.ToListAsync());
            await db.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var summary = await _client.GetFromJsonAsync<BackupSummaryDto>("/api/admin/backups/summary");
        Assert.Equal(0, summary!.TotalBackups);
        Assert.Equal(0, summary.CompletedBackups);
        Assert.Equal(0, summary.PendingBackups);
        Assert.False(summary.HasRunningOperations);
        Assert.Null(summary.LatestBackup);
        Assert.Null(summary.LatestRestore);
    }

    [Fact]
    public async Task Backups_CombineFiltersAndKeepCursorStableWhenANewRecordIsInserted()
    {
        As("ADMIN", "admin");
        const string filters = "search=%20Daily%20&status=COMPLETED&limit=1" +
            "&fromUtc=2026-10-22T07:00:00%2B07:00&toUtc=2026-10-23T07:00:00%2B07:00";
        var first = await _client.GetFromJsonAsync<HistoryPageDto<BackupHistoryDto>>(
            "/api/admin/backups?" + filters + "&afterId=9");
        var item = Assert.Single(first!.Items);
        Assert.Equal(3, item.Id);
        Assert.Equal("COMPLETED", item.Status);
        Assert.Equal(TimeSpan.Zero, item.CreatedAtUtc.Offset);
        Assert.Equal(new DateTimeOffset(2026, 10, 22, 1, 0, 0, TimeSpan.Zero), item.CreatedAtUtc);
        Assert.True(first.HasMore);
        Assert.Equal(3, first.NextAfterId);

        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.BackupRecords.Add(Backup(10, "Daily new", BackupRecordStatus.Completed, Start.AddHours(3)));
            await context.SaveChangesAsync();
        }

        var next = await _client.GetFromJsonAsync<HistoryPageDto<BackupHistoryDto>>(
            "/api/admin/backups?" + filters + "&afterId=" + first.NextAfterId);
        Assert.Equal(2, Assert.Single(next!.Items).Id);
        Assert.False(next.HasMore);
        Assert.Null(next.NextAfterId);
    }

    [Fact]
    public async Task Restores_FilterByBackupStatusDatesAndCursorAndIncludeBackupName()
    {
        As("ADMIN", "admin");
        const string filters = "backupId=2&status=COMPLETED&limit=1" +
            "&fromUtc=2026-10-22T00:00:00Z&toUtc=2026-10-23T00:00:00Z";
        var first = await _client.GetFromJsonAsync<HistoryPageDto<RestoreHistoryDto>>(
            "/api/admin/restores?" + filters + "&afterId=8");
        var item = Assert.Single(first!.Items);
        Assert.Equal(3, item.Id);
        Assert.Equal(2, item.BackupId);
        Assert.Equal("Daily base", item.BackupName);
        Assert.Equal("COMPLETED", item.Status);
        Assert.Equal(TimeSpan.Zero, item.StartedAtUtc!.Value.Offset);
        Assert.True(first.HasMore);
        Assert.Equal(3, first.NextAfterId);

        var next = await _client.GetFromJsonAsync<HistoryPageDto<RestoreHistoryDto>>(
            "/api/admin/restores?" + filters + "&afterId=" + first.NextAfterId);
        Assert.Equal(2, Assert.Single(next!.Items).Id);
        Assert.False(next.HasMore);
        Assert.Null(next.NextAfterId);
    }

    [Theory]
    [InlineData("/api/admin/backups?limit=0")]
    [InlineData("/api/admin/backups?limit=101")]
    [InlineData("/api/admin/backups?afterId=0")]
    [InlineData("/api/admin/backups?status=999")]
    [InlineData("/api/admin/backups?status=unknown")]
    [InlineData("/api/admin/backups?fromUtc=invalid")]
    [InlineData("/api/admin/backups?fromUtc=2026-10-23T00:00:00Z&toUtc=2026-10-22T00:00:00Z")]
    [InlineData("/api/admin/restores?limit=0")]
    [InlineData("/api/admin/restores?limit=101")]
    [InlineData("/api/admin/restores?afterId=-1")]
    [InlineData("/api/admin/restores?backupId=0")]
    [InlineData("/api/admin/restores?status=999")]
    [InlineData("/api/admin/restores?status=unknown")]
    [InlineData("/api/admin/restores?toUtc=invalid")]
    [InlineData("/api/admin/restores?fromUtc=2026-10-22T00:00:00Z&toUtc=2026-10-22T00:00:00Z")]
    [InlineData("/api/admin/backups/0")]
    [InlineData("/api/admin/restores/-1")]
    public async Task InvalidInput_Returns400(string route)
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync(route);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Backups_RejectOverlongSearch()
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync("/api/admin/backups?search=" + new string('a', 256));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EmptyLists_ReturnPublicPagingFieldsAndNoCursor()
    {
        As("ADMIN", "admin");
        foreach (var route in new[] { "/api/admin/backups?search=does-not-exist", "/api/admin/restores?backupId=999" })
        {
            using var response = await _client.GetAsync(route);
            response.EnsureSuccessStatusCode();
            Assert.Equal(true, response.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(0, json.RootElement.GetProperty("items").GetArrayLength());
            Assert.False(json.RootElement.GetProperty("hasMore").GetBoolean());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("nextAfterId").ValueKind);
        }
    }

    [Theory]
    [InlineData("/api/admin/backups/999")]
    [InlineData("/api/admin/restores/999")]
    public async Task MissingDetail_Returns404(string route)
    {
        As("ADMIN", "admin");
        using var response = await _client.GetAsync(route);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Details_ReturnExistingRecordsWithoutChangingHistory()
    {
        As("ADMIN", "admin");
        var backup = await _client.GetFromJsonAsync<BackupHistoryDto>("/api/admin/backups/8");
        Assert.Equal(8, backup!.Id);
        Assert.Equal("DELETED", backup.Status);
        Assert.Equal(TimeSpan.Zero, backup.CreatedAtUtc.Offset);
        var restore = await _client.GetFromJsonAsync<RestoreHistoryDto>("/api/admin/restores/4");
        Assert.Equal(4, restore!.Id);
        Assert.Equal(4, restore.BackupId);
        Assert.Equal("Release", restore.BackupName);
        Assert.Equal("COMPLETED", restore.Status);
        Assert.Equal(new DateTimeOffset(2026, 10, 22, 2, 0, 0, TimeSpan.Zero), restore.StartedAtUtc);

        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(9, await context.BackupRecords.CountAsync());
        Assert.Equal(8, await context.RestoreHistories.CountAsync());
    }

    [Fact]
    public void Swagger_DescribesFourTypedGetEndpointsAndDirectQueryParameters()
    {
        var document = _app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        foreach (var route in new[] { "/api/admin/backups", "/api/admin/restores" })
        {
            var list = document.Paths[route].Operations[OperationType.Get];
            Assert.NotNull(list.Responses["200"].Content["application/json"].Schema.Reference);
            Assert.Contains("400", list.Responses.Keys);
            Assert.Contains("401", list.Responses.Keys);
            Assert.Contains("403", list.Responses.Keys);
            Assert.All(list.Parameters, parameter => Assert.Equal(ParameterLocation.Query, parameter.In));
            var expected = route.EndsWith("backups", StringComparison.Ordinal)
                ? new[] { "afterid", "fromutc", "limit", "search", "status", "toutc" }
                : new[] { "afterid", "backupid", "fromutc", "limit", "status", "toutc" };
            Assert.Equal(expected, list.Parameters.Select(parameter => parameter.Name.ToLowerInvariant()).Order());
            Assert.Contains("404", document.Paths[route + "/{id}"].Operations[OperationType.Get].Responses.Keys);
        }
    }

    [Fact]
    public async Task Create_PersistsQueuedRequestAndReturnsDetailLocation()
    {
        As("ADMIN", "admin");
        using var response = await _client.PostAsJsonAsync("/api/admin/backups", new
        {
            BackupName = "  Manual backup  ", Reason = "  Before release  "
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<CreateBackupResponseDto>();
        Assert.True(result!.BackupId > 0);
        Assert.Equal("QUEUED", result.Status);
        Assert.NotNull(response.Headers.Location);
        var detail = await _client.GetFromJsonAsync<BackupHistoryDto>(response.Headers.Location);
        Assert.Equal(result.BackupId, detail!.Id);
        Assert.Equal("Manual backup", detail.BackupName);
        Assert.Equal("Before release", detail.Reason);
        Assert.Equal("admin", detail.RequestedByUserId);
        Assert.Equal("QUEUED", detail.Status);
        using var scope = _app.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>()
            .BackupRecords.SingleAsync(x => x.Id == result.BackupId);
        Assert.Equal(BackupRecordStatus.Queued, row.Status);
    }

    [Fact]
    public async Task Create_ExistingNameReturns409WithoutAddingAnotherRecord()
    {
        As("ADMIN", "admin");
        using var response = await _client.PostAsJsonAsync("/api/admin/backups", new { BackupName = " Release " });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(ErrorCode.BackupNameAlreadyExists.Code, json.RootElement.GetProperty("Code").GetInt32());
        using var scope = _app.Services.CreateScope();
        Assert.Equal(9, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().BackupRecords.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_InvalidNameReturns400(string name)
    {
        As("ADMIN", "admin");
        using var response = await _client.PostAsJsonAsync("/api/admin/backups", new { BackupName = name });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null, "admin", HttpStatusCode.Unauthorized)]
    [InlineData("MANAGER", "manager", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "manager", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "suspended", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "missing-user", HttpStatusCode.Forbidden)]
    public async Task Create_EnforcesAuthenticationAndCurrentAdminAccount(
        string? role, string userId, HttpStatusCode expected)
    {
        if (role is not null) As(role, userId);
        using var response = await _client.PostAsJsonAsync("/api/admin/backups", new { BackupName = "Denied" });
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Create_DisabledBackupReturns503WithoutQueuingWork()
    {
        As("ADMIN", "admin");
        _app.Services.GetRequiredService<TestBackupEngine>().IsEnabled = false;
        using var response = await _client.PostAsJsonAsync("/api/admin/backups", new { BackupName = "Disabled" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var scope = _app.Services.CreateScope();
        Assert.Equal(9, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().BackupRecords.CountAsync());
    }

    [Fact]
    public async Task QueuedRestore_ReturnsNullStartTimeUntilExecutionBegins()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            db.RestoreHistories.Add(new RestoreHistory
            {
                Id = 9, BackupId = 4, RequestedByUserId = "admin",
                Reason = "Validate restored database", TargetDatabase = "campusjob_restore_test",
                RequestedAtUtc = DateTime.SpecifyKind(Start, DateTimeKind.Utc)
            });
            await db.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var detail = await _client.GetFromJsonAsync<RestoreHistoryDto>("/api/admin/restores/9");
        Assert.Equal("QUEUED", detail!.Status);
        Assert.Null(detail.StartedAtUtc);
        Assert.Equal("campusjob_restore_test", detail.TargetDatabase);
        var page = await _client.GetFromJsonAsync<HistoryPageDto<RestoreHistoryDto>>(
            "/api/admin/restores?status=QUEUED&fromUtc=2026-10-22T00:00:00Z&toUtc=2026-10-23T00:00:00Z");
        Assert.Equal(detail.Id, Assert.Single(page!.Items).Id);
    }

    [Fact]
    public async Task RestoreCreate_PersistsRequestAndExposesMetadataAtLocation()
    {
        As("ADMIN", "admin");
        using var response = await _client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = 4, Reason = "  Verify release backup  " });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<CreateRestoreResponse>();
        Assert.Equal("QUEUED", result!.Status);
        Assert.Matches("^campusjob_restore_[a-f0-9]{32}$", result.TargetDatabase);
        Assert.NotNull(response.Headers.Location);
        var detail = await _client.GetFromJsonAsync<RestoreHistoryDto>(response.Headers.Location);
        Assert.Equal(result.RestoreId, detail!.Id);
        Assert.Equal(result.TargetDatabase, detail.TargetDatabase);
        Assert.Equal("admin", detail.RequestedByUserId);
        Assert.Equal("Verify release backup", detail.Reason);
        Assert.Equal("Release", detail.BackupName);
        Assert.Null(detail.StartedAtUtc);
        Assert.Null(detail.CompletedAtUtc);
        Assert.Null(detail.ErrorMessage);
        Assert.Equal(TimeSpan.Zero, detail.RequestedAtUtc.Offset);
    }

    [Theory]
    [InlineData(0, "Check", HttpStatusCode.BadRequest)]
    [InlineData(4, "  ", HttpStatusCode.BadRequest)]
    [InlineData(999, "Check", HttpStatusCode.NotFound)]
    [InlineData(7, "Check", HttpStatusCode.Conflict)]
    [InlineData(8, "Check", HttpStatusCode.Conflict)]
    public async Task RestoreCreate_RejectsInvalidOrUnrestorableBackup(
        long backupId, string reason, HttpStatusCode expected)
    {
        As("ADMIN", "admin");
        using var response = await _client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = backupId, Reason = reason });
        Assert.Equal(expected, response.StatusCode);
        using var scope = _app.Services.CreateScope();
        Assert.Equal(8, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>()
            .RestoreHistories.CountAsync());
    }

    [Theory]
    [InlineData(null, "admin", HttpStatusCode.Unauthorized)]
    [InlineData("MANAGER", "manager", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "manager", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "suspended", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "missing-user", HttpStatusCode.Forbidden)]
    public async Task RestoreCreate_RequiresAnActiveAdmin(
        string? role, string userId, HttpStatusCode expected)
    {
        if (role is not null) As(role, userId);
        using var response = await _client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = 4, Reason = "Check" });
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task RestoreCreate_DisabledEngineDoesNotQueueWork()
    {
        As("ADMIN", "admin");
        _app.Services.GetRequiredService<TestRestoreEngine>().IsEnabled = false;
        using var response = await _client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = 4, Reason = "Check" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var scope = _app.Services.CreateScope();
        Assert.Equal(8, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>()
            .RestoreHistories.CountAsync());
    }

    [Fact]
    public async Task History_MapsArtifactAndExecutionMetadataInListAndDetail()
    {
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var row = await db.BackupRecords.SingleAsync(x => x.Id == 4);
            row.RequestedByUserId = "admin";
            row.Reason = "Before release";
            row.StartedAtUtc = Start.AddHours(2);
            row.CompletedAtUtc = Start.AddHours(2).AddMinutes(1);
            row.SizeBytes = 4096;
            row.Sha256 = new string('a', 64);
            row.AttemptCount = 2;
            await db.SaveChangesAsync();
        }
        As("ADMIN", "admin");
        var detail = await _client.GetFromJsonAsync<BackupHistoryDto>("/api/admin/backups/4");
        var page = await _client.GetFromJsonAsync<HistoryPageDto<BackupHistoryDto>>("/api/admin/backups?search=Release");
        foreach (var row in new[] { detail!, Assert.Single(page!.Items) })
        {
            Assert.Equal("admin", row.RequestedByUserId);
            Assert.Equal("Before release", row.Reason);
            Assert.Equal(TimeSpan.Zero, row.StartedAtUtc!.Value.Offset);
            Assert.Equal(TimeSpan.FromMinutes(1), row.CompletedAtUtc!.Value - row.StartedAtUtc.Value);
            Assert.Equal(4096, row.SizeBytes);
            Assert.Equal(new string('a', 64), row.Sha256);
            Assert.Equal(2, row.AttemptCount);
        }
    }

    private sealed class TestBackupEngine : IDatabaseBackupEngine
    {
        public bool IsEnabled { get; set; } = true;
        public Task<BackupArtifact> CreateAsync(long backupId, string executionToken, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The request handler must not execute the database dump.");
    }

    private sealed class TestRestoreEngine : IDatabaseRestoreEngine
    {
        public bool IsEnabled { get; set; } = true;
        public Task RestoreAsync(BackupArtifact artifact, string targetDatabase,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The HTTP request must only queue the restore.");
    }

    private void As(string role, string userId)
    {
        _client.DefaultRequestHeaders.Remove("X-Test-Role");
        _client.DefaultRequestHeaders.Remove("X-Test-User");
        _client.DefaultRequestHeaders.Add("X-Test-Role", role);
        _client.DefaultRequestHeaders.Add("X-Test-User", userId);
    }

    private static async Task SeedAsync(CampusJobDbContext context)
    {
        context.Roles.AddRange(new Role { Id = 1, Name = "ADMIN" }, new Role { Id = 2, Name = "MANAGER" });
        context.Users.AddRange(new[] { ("admin", 1L), ("manager", 2L), ("suspended", 1L) }
            .Select(row => new User
            {
                Id = row.Item1, Username = row.Item1, Email = row.Item1 + "@test.local", RoleId = row.Item2,
                AccountStatus = row.Item1 == "suspended" ? AccountStatus.Suspended : AccountStatus.Active
            }));
        context.BackupRecords.AddRange(
            Backup(1, "Daily old", BackupRecordStatus.Completed, Start.AddSeconds(-1)),
            Backup(2, "Daily base", BackupRecordStatus.Completed, Start),
            Backup(3, "Daily next", BackupRecordStatus.Completed, Start.AddHours(1)),
            Backup(4, "Release", BackupRecordStatus.Completed, Start.AddHours(2)),
            Backup(5, "Daily upper bound", BackupRecordStatus.Completed, Start.AddDays(1)),
            Backup(6, "Daily failed", BackupRecordStatus.Failed, Start.AddHours(2)),
            Backup(7, "Daily creating", BackupRecordStatus.Creating, Start.AddHours(2)),
            Backup(8, "Daily deleted", BackupRecordStatus.Deleted, Start.AddHours(2)),
            Backup(9, "Daily cursor boundary", BackupRecordStatus.Completed, Start.AddHours(2)));
        context.RestoreHistories.AddRange(
            Restore(1, 2, RestoreHistoryStatus.Completed, Start.AddSeconds(-1)),
            Restore(2, 2, RestoreHistoryStatus.Completed, Start),
            Restore(3, 2, RestoreHistoryStatus.Completed, Start.AddHours(1)),
            Restore(4, 4, RestoreHistoryStatus.Completed, Start.AddHours(2)),
            Restore(5, 2, RestoreHistoryStatus.Completed, Start.AddDays(1)),
            Restore(6, 2, RestoreHistoryStatus.Failed, Start.AddHours(2)),
            Restore(7, 2, RestoreHistoryStatus.Running, Start.AddHours(2)),
            Restore(8, 2, RestoreHistoryStatus.Completed, Start.AddHours(2)));
        await context.SaveChangesAsync();
    }

    private static BackupRecord Backup(long id, string name, BackupRecordStatus status, DateTime time) =>
        new()
        {
            Id = id, BackupName = name, Status = status, CreatedAtUtc = time,
            StorageKey = $"backup-{id}-{new string('a', 32)}.sql.gz",
            SizeBytes = 4096, Sha256 = new string('a', 64)
        };

    private static RestoreHistory Restore(long id, long backupId, RestoreHistoryStatus status, DateTime time) =>
        new()
        {
            Id = id, BackupId = backupId, Status = status,
            RequestedAtUtc = time, StartedAtUtc = time
        };

    private sealed class HistoryTestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }

    private sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, Request.Headers["X-Test-User"].ToString()),
                new Claim(ClaimTypes.Role, role.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
