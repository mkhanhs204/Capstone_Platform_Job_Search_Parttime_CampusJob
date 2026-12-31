using System.Data.Common;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public partial class MyApplicationHistoryTests
{
    private static readonly DateTime SigningTime = new(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc);
    private readonly TestDocumentStorage _documents = new();

    [Theory]
    [InlineData("/api/applications/5", null, HttpStatusCode.Unauthorized)]
    [InlineData("/api/applications/5", "RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("/api/applications/5", "MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("/api/applications/5", "ADMIN", HttpStatusCode.Forbidden)]
    [InlineData("/api/applications/5/cv/access", null, HttpStatusCode.Unauthorized)]
    [InlineData("/api/applications/5/cv/access", "RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("/api/applications/5/cv/access", "MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("/api/applications/5/cv/access", "ADMIN", HttpStatusCode.Forbidden)]
    public async Task DetailAndCv_RequireAuthenticatedJobSeeker(string path, string? role, HttpStatusCode status)
    {
        if (role is not null) Authenticate("seeker-a", role);
        using var response = await _client.GetAsync(path);
        Assert.Equal(status, response.StatusCode);
        Assert.Empty(_documents.Reads);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/cv/access")]
    public async Task DetailAndCv_RejectExpiredToken(string suffix)
    {
        Authenticate("seeker-a", expired: true);
        using var response = await _client.GetAsync("/api/applications/5" + suffix);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_documents.Reads);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/cv/access")]
    public async Task DetailAndCv_HideOtherAccountsAndMissingApplicationsIdentically(string suffix)
    {
        Authenticate("seeker-b");
        using var foreign = await _client.GetAsync("/api/applications/5" + suffix + "?jobSeekerId=seeker-a");
        using var missing = await _client.GetAsync("/api/applications/999" + suffix);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(await missing.Content.ReadAsStringAsync(), await foreign.Content.ReadAsStringAsync());
        Assert.Empty(_documents.Reads);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, (int)AiScreeningTaskStatus.Pending)]
    public async Task Detail_ShowsAiAsWaitingOnlyWhenTheSeekerConsented(bool consented, int? expected)
    {
        using (var scope = _app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Applications.FindAsync(5L))!.AiConsentAtUtc = consented ? AppliedAt : null;
            (await context.AiScreeningTasks.FindAsync(1L))!.Status = AiScreeningTaskStatus.Pending;
            await context.SaveChangesAsync();
        }
        Authenticate("seeker-a");

        using var body = JsonDocument.Parse(await _client.GetStringAsync("/api/applications/5"));

        var status = body.RootElement.GetProperty("aiScreeningStatus");
        Assert.Equal(expected, status.ValueKind == JsonValueKind.Null ? null : status.GetInt32());
    }

    [Fact]
    public async Task Detail_ReturnsRecordedProgressAndAllowlistedCriteriaWithoutInternalData()
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/5");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(json);
        var detail = body.RootElement;
        Assert.Equal(5, detail.GetProperty("id").GetInt64());
        Assert.Equal(2, detail.GetProperty("jobId").GetInt64());
        Assert.Equal(22, detail.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal("Submitted cover letter", detail.GetProperty("coverNote").GetString());
        Assert.Equal("Job location", detail.GetProperty("address").GetString());
        Assert.Equal("https://company.example.test", detail.GetProperty("companyWebsiteUrl").GetString());
        Assert.True(detail.GetProperty("hasCvSnapshot").GetBoolean());
        Assert.Equal((int)ApplicationStatus.Offered, detail.GetProperty("status").GetInt32());
        Assert.Equal((int)AiScreeningTaskStatus.Completed, detail.GetProperty("aiScreeningStatus").GetInt32());
        Assert.Equal(AppliedAt.AddHours(12), detail.GetProperty("offerExpiresAtUtc").GetDateTime());
        Assert.Equal(new long[] { 10, 11 }, detail.GetProperty("statusHistory").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt64()).ToArray());
        Assert.Equal(new long[] { 90, 91 }, detail.GetProperty("criteriaResults").EnumerateArray()
            .Select(item => item.GetProperty("criterionId").GetInt64()).ToArray());
        Assert.Equal("Experience", detail.GetProperty("criteriaResults")[0].GetProperty("criterionName").GetString());
        Assert.DoesNotContain("INTERNAL_ONLY", json);
        Assert.False(detail.TryGetProperty("cvSnapshotUrl", out _));
        Assert.False(detail.TryGetProperty("portfolio", out _));
        Assert.Empty(_documents.Reads);
    }

    [Fact]
    public async Task Detail_HiddenJobAndMissingSnapshotRemainReadableWithoutStorage()
    {
        _documents.Failure = ErrorCode.ProtectedDocumentStorageNotConfigured;
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Hidden job", body.RootElement.GetProperty("jobTitle").GetString());
        Assert.Equal(25000m, body.RootElement.GetProperty("salary").GetDecimal());
        Assert.False(body.RootElement.GetProperty("hasCvSnapshot").GetBoolean());
        Assert.Empty(body.RootElement.GetProperty("statusHistory").EnumerateArray());
        Assert.Empty(body.RootElement.GetProperty("criteriaResults").EnumerateArray());
        Assert.Empty(_documents.Reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CvAccess_SignsSubmittedSnapshotWithExpiryAndRequestedDisposition(bool download)
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync($"/api/applications/5/cv/access?download={download}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var url = new Uri(body.RootElement.GetProperty("accessUrl").GetString()!);
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.Equal("authenticated", query["type"].ToString());
        Assert.EndsWith("11111111111111111111111111111111.pdf", query["public_id"].ToString());
        Assert.Equal(download ? "true" : "false", query["attachment"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(query["signature"]));
        Assert.Equal(SigningTime.AddMinutes(5), body.RootElement.GetProperty("expiresAtUtc").GetDateTime());
        Assert.Equal(SnapshotReference(), Assert.Single(_documents.Reads).Reference);
        Assert.Equal("seeker-a", _documents.Reads[0].Owner);
    }

    [Fact]
    public async Task CvAccess_MissingSnapshotDoesNotFallBackToCurrentCv()
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/1/cv/access");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(3019, error.RootElement.GetProperty("Code").GetInt32());
        Assert.Empty(_documents.Reads);
    }

    [Fact]
    public async Task CvAccess_StillUsesSnapshotAfterCurrentCvIsReplacedAndDeleted()
    {
        Authenticate("seeker-a");
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var cv = await context.JobSeekerCvs.SingleAsync();
            cv.FileUrl = SnapshotReference("33333333333333333333333333333333.pdf");
            await context.SaveChangesAsync();
        }
        using var replaced = await _client.GetAsync("/api/applications/5/cv/access");
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            context.JobSeekerCvs.Remove(await context.JobSeekerCvs.SingleAsync());
            await context.SaveChangesAsync();
        }
        using var deleted = await _client.GetAsync("/api/applications/5/cv/access");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(2, _documents.Reads.Count);
        Assert.All(_documents.Reads, read => Assert.Equal(SnapshotReference(), read.Reference));
    }

    [Fact]
    public async Task CvAccess_RejectsLegacyPublicReferenceWhileDetailRemainsReadable()
    {
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Applications.FindAsync(5L))!.CvSnapshotUrl = "https://public.example.test/legacy.pdf";
            await context.SaveChangesAsync();
        }
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/5/cv/access");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var detail = await _client.GetAsync("/api/applications/5");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Fact]
    public async Task CvAccess_StorageFailureDoesNotBreakDetailOrChangeBusinessRecords()
    {
        _documents.Failure = ErrorCode.ProtectedDocumentStorageNotConfigured;
        Authenticate("seeker-a");
        using var failed = await _client.GetAsync("/api/applications/5/cv/access");
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        using var detail = await _client.GetAsync("/api/applications/5");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(SnapshotReference(), (await context.Applications.FindAsync(5L))!.CvSnapshotUrl);
        Assert.Equal(ApplicationStatus.Offered, (await context.Applications.FindAsync(5L))!.Status);
        Assert.Equal(2, await context.ApplicationStatusHistories.CountAsync());
        Assert.Equal(5, await context.Applications.CountAsync());
        Assert.Empty(await context.NotificationOutboxes.ToListAsync());
    }

    [Fact]
    public async Task DetailAndCv_ReadsAreUntrackedAndPropagateCancellation()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var repository = new ApplicationRepository(context);
        Assert.NotNull(await repository.GetMyApplicationDetailAsync(5, "seeker-a"));
        Assert.True((await repository.GetMyApplicationCvSnapshotAsync(5, "seeker-a")).Exists);
        Assert.Empty(context.ChangeTracker.Entries());
        var currentUser = new TestCurrentUser(true, "seeker-a");
        using var cancellation = new CancellationTokenSource();
        var handler = new GetApplicationCvAccessHandler(currentUser, repository, _documents);
        await handler.HandleAsync(new(5), cancellation.Token);
        Assert.Equal(cancellation.Token, Assert.Single(_documents.Reads).CancellationToken);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.HandleAsync(new(5), cancellation.Token));
    }

    [Theory]
    [InlineData(false, "seeker-a")]
    [InlineData(true, null)]
    public async Task DetailAndCv_HandlersRejectMissingIdentityBeforeReading(bool authenticated, string? id)
    {
        var user = new TestCurrentUser(authenticated, id);
        var detail = new GetApplicationDetailHandler(null!, user, null!);
        var error = await Assert.ThrowsAsync<AppException>(() => detail.HandleAsync(new(5)));
        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);
        var access = new GetApplicationCvAccessHandler(user, null!, _documents);
        error = await Assert.ThrowsAsync<AppException>(() => access.HandleAsync(new(5)));
        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);
        Assert.Empty(_documents.Reads);
    }

    [Fact]
    public async Task DetailAndCv_TranslateOwnershipPredicateWithMySqlProvider()
    {
        var capture = new DetailSqlCapture();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), capture).Options);
        var repository = new ApplicationRepository(context);
        await Assert.ThrowsAsync<SqlCapturedException>(() => repository.GetMyApplicationDetailAsync(5, "seeker-a"));
        await Assert.ThrowsAsync<SqlCapturedException>(() => repository.GetMyApplicationCvSnapshotAsync(5, "seeker-a"));
        Assert.Equal(2, capture.Commands.Count);
        Assert.All(capture.Commands, command =>
        {
            Assert.Contains("WHERE", command.Sql);
            Assert.Contains("seeker-a", command.Parameters);
            Assert.Contains(5L, command.Parameters);
        });
        var cvSql = capture.Commands[1].Sql;
        Assert.Contains("cv_snapshot_url", cvSql);
        Assert.DoesNotContain("JOIN", cvSql);
        Assert.DoesNotContain("cover_letter", cvSql);
    }

    private async Task SeedDetailDataAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var application = (await context.Applications.FindAsync(5L))!;
        application.CvSnapshotUrl = SnapshotReference();
        application.CoverLetter = "Submitted cover letter";
        application.OfferedAtUtc = AppliedAt.AddHours(1);
        var job = (await context.Jobs.FindAsync(2L))!;
        job.Address = "Job location";
        var recruiter = (await context.Recruiters.FindAsync("recruiter"))!;
        recruiter.WebsiteUrl = "https://company.example.test";
        recruiter.CitizenIdEncrypted = "INTERNAL_ONLY_CCCD";
        context.ApplicationStatusHistories.AddRange(
            new ApplicationStatusHistory { Id = 11, ApplicationId = 5, OldStatus = "PENDING", NewStatus = "OFFERED", ReasonCode = "RECRUITER_SENT_OFFER", CreatedAtUtc = AppliedAt, Details = "INTERNAL_ONLY_AUDIT", ActorUserId = "INTERNAL_ONLY_ACTOR" },
            new ApplicationStatusHistory { Id = 10, ApplicationId = 5, NewStatus = "PENDING", CreatedAtUtc = AppliedAt });
        context.JobCandidateCriteria.AddRange(
            new JobCandidateCriterion { Id = 90, JobId = 2, CriterionName = "Experience", CriterionValue = "INTERNAL_ONLY_CRITERION" },
            new JobCandidateCriterion { Id = 91, JobId = 2, CriterionName = "Skill" });
        context.ApplicationCriteriaResults.AddRange(
            new ApplicationCriteriaResult { Id = 91, ApplicationId = 5, CriterionId = 91, MatchStatus = CriteriaMatchStatus.Match, AiReason = "INTERNAL_ONLY_AI_REASON" },
            new ApplicationCriteriaResult { Id = 90, ApplicationId = 5, CriterionId = 90, MatchStatus = CriteriaMatchStatus.Unknown });
        context.AiScreeningTasks.Add(new AiScreeningTask { Id = 1, ApplicationId = 5, Status = AiScreeningTaskStatus.Completed, LastError = "INTERNAL_ONLY_WORKER" });
        context.JobSeekerCvs.Add(new JobSeekerCv
        {
            Id = 100, JobSeekerId = "seeker-a", FileUrl = SnapshotReference("22222222222222222222222222222222.pdf")
        });
        await context.SaveChangesAsync();
    }

    private static string SnapshotReference(string fileName = "11111111111111111111111111111111.pdf")
    {
        var owner = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("seeker-a"))).ToLowerInvariant();
        return $"https://res.cloudinary.com/test-cloud/raw/authenticated/campusjob/cvs/{owner}/{fileName}";
    }

    private sealed class TestDocumentStorage : IProtectedDocumentStorage
    {
        private readonly CloudinaryProtectedDocumentStorage _signer = new(Options.Create(new CloudinaryCvStorageOptions
        {
            CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "test-secret", CvAccessLifetimeSeconds = 300
        }), new FixedClock());
        public ErrorCode? Failure { get; set; }
        public List<(string Reference, string Owner, CancellationToken CancellationToken)> Reads { get; } = [];
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download,
            CancellationToken cancellationToken = default)
        {
            Reads.Add((resourceReference, ownerId, cancellationToken));
            if (Failure is not null) throw new AppException(Failure);
            return _signer.CreateReadAccessAsync(resourceReference, ownerId, download, cancellationToken);
        }
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Read endpoints cannot upload files.");
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Read endpoints cannot delete files.");
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => SigningTime;
    }

    private sealed class SqlCapturedException : Exception { }

    private sealed class DetailSqlCapture : DbCommandInterceptor
    {
        public List<(string Sql, object?[] Parameters)> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray()));
            // Stop after provider translation; split queries need a real result schema to materialize.
            throw new SqlCapturedException();
        }
    }
}
