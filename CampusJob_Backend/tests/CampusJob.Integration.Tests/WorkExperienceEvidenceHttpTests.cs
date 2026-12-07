using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public partial class WorkExperienceEndpointTests
{
    private readonly EvidenceStorage _evidenceStorage = new();
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jZl8AAAAASUVORK5CYII=");
    private static async Task<HttpResponseMessage> UploadEvidence(HttpClient client, WorkExperienceDto item)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(Png); content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", "proof.png"); form.Add(new StringContent(item.Version.ToString()), "version");
        return await client.PostAsync($"{Route}/{item.Id}/evidence", form);
    }

    [ApplicationMySqlFact]
    public async Task EvidenceLifecycleEnforcesThreeImagesAndDurablyRetriesCloudCleanup()
    {
        var scenario = await database.SeedAsync(); await using var app = await HostAsync(); using var client = Client(app, scenario.Owner);
        using var create = await client.PostAsJsonAsync(Route, Payload());
        var item = (await create.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        for (var index = 1; index <= 3; index++)
        {
            using var upload = await UploadEvidence(client, item); Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
            var updated = (await upload.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
            Assert.Equal(index, updated.Evidence.Count); Assert.NotEqual(item.Version, updated.Version); item = updated;
            Assert.DoesNotContain("private-reference", await upload.Content.ReadAsStringAsync());
        }
        using var fourth = await UploadEvidence(client, item); Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
        Assert.Equal(3, _evidenceStorage.Uploads);
        var first = item.Evidence[0];
        using var access = await client.GetAsync($"{Route}/{item.Id}/evidence/{first.Id}/access");
        Assert.Equal(HttpStatusCode.OK, access.StatusCode); Assert.True(access.Headers.CacheControl?.NoStore);
        using var deleted = await client.DeleteAsync($"{Route}/{item.Id}/evidence/{first.Id}?version={item.Version}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        item = (await deleted.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!; Assert.Equal(2, item.Evidence.Count);
        using var removedAccess = await client.GetAsync($"{Route}/{item.Id}/evidence/{first.Id}/access"); Assert.Equal(HttpStatusCode.NotFound, removedAccess.StatusCode);
        _evidenceStorage.DeleteFails = true;
        await RunCleanup();
        await using (var verify = database.Context())
        {
            var pending = await verify.WorkExperienceEvidenceCleanups.SingleAsync(e => e.OwnerId == scenario.Owner);
            Assert.Equal(1, pending.Attempts); Assert.True(pending.NextAttemptAtUtc > DateTime.UtcNow);
            pending.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(-1); await verify.SaveChangesAsync();
        }
        _evidenceStorage.DeleteFails = false; await RunCleanup();
        using var parentDelete = await client.DeleteAsync($"{Route}/{item.Id}?version={item.Version}"); Assert.Equal(HttpStatusCode.NoContent, parentDelete.StatusCode);
        await using (var verify = database.Context())
        {
            Assert.False(await verify.WorkExperienceEvidence.AnyAsync(e => e.WorkExperienceId == item.Id));
            Assert.Equal(2, await verify.WorkExperienceEvidenceCleanups.CountAsync(e => e.OwnerId == scenario.Owner));
            Assert.Equal(scenario.OriginalCv, (await verify.JobSeekerCvs.SingleAsync(e => e.JobSeekerId == scenario.Owner)).FileUrl);
        }
        await RunCleanup();
        await using var final = database.Context(); Assert.False(await final.WorkExperienceEvidenceCleanups.AnyAsync(e => e.OwnerId == scenario.Owner));
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentUploadsAtThirdSlotCommitOnlyOneAndCompensateTheLosingImage()
    {
        var scenario = await database.SeedAsync(); long id;
        await using (var seed = database.Context())
        {
            var experience = JobSeekerWorkExperience.Create(scenario.Owner, "Role", "Org", CampusJob.Domain.Enums.EmploymentType.PartTime, Start, null, true, null, null, DateTime.UtcNow);
            for (var index = 0; index < 2; index++) experience.Evidence.Add(new() { OriginalFileName = "old.png", ContentType = "image/png", StorageReference = "old-private-reference", UploadedAtUtc = DateTime.UtcNow });
            seed.JobSeekerWorkExperiences.Add(experience); await seed.SaveChangesAsync(); id = experience.Id;
        }
        await using var app = await HostAsync(); using var client = Client(app, scenario.Owner);
        var item = (await client.GetFromJsonAsync<WorkExperienceDto>(Route + "/" + id, Json))!;
        _evidenceStorage.ExpectedUploads = 2;
        var results = await Task.WhenAll(UploadEvidence(client, item), UploadEvidence(client, item));
        try { Assert.Equal(new[] { 201, 409 }, results.Select(r => (int)r.StatusCode).Order()); }
        finally { foreach (var response in results) response.Dispose(); }
        Assert.Equal(1, _evidenceStorage.Deletes);
        await using var verify = database.Context(); Assert.Equal(3, await verify.WorkExperienceEvidence.CountAsync(e => e.WorkExperienceId == id));
    }

    [ApplicationMySqlFact]
    public async Task DeletingParentWhileUploadIsInFlightRejectsAndCompensatesTheUpload()
    {
        var scenario = await database.SeedAsync(); await using var app = await HostAsync(); using var client = Client(app, scenario.Owner);
        using var create = await client.PostAsJsonAsync(Route, Payload()); var item = (await create.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        _evidenceStorage.BlockUpload = true;
        var pending = UploadEvidence(client, item);
        try
        {
            await _evidenceStorage.UploadReached.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var deleted = await client.DeleteAsync($"{Route}/{item.Id}?version={item.Version}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
        finally { _evidenceStorage.ReleaseUpload.TrySetResult(); }
        using var upload = await pending; Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Equal(1, _evidenceStorage.Deletes);
        await using var verify = database.Context(); Assert.False(await verify.WorkExperienceEvidence.AnyAsync(e => e.WorkExperienceId == item.Id));
    }

    [ApplicationMySqlFact]
    public async Task HiddenApplicantEvidenceIsVisibleOnlyToOwningRecruiterAndNeverThroughAnotherApplication()
    {
        var scenario = await database.SeedAsync(); var other = await database.SeedAsync(); long applicationId, otherApplicationId; string recruiter;
        await using (var seed = database.Context())
        {
            recruiter = (await seed.Jobs.FindAsync(scenario.JobId))!.RecruiterId;
            var application = new CampusJob.Domain.Entities.Application { JobId = scenario.JobId, JobTimeSlotId = scenario.FirstShift, JobSeekerId = scenario.Owner, CvSnapshotUrl = scenario.OriginalCv };
            var otherApplication = new CampusJob.Domain.Entities.Application { JobId = scenario.JobId, JobTimeSlotId = scenario.FirstShift, JobSeekerId = other.Owner, CvSnapshotUrl = other.OriginalCv };
            seed.Applications.AddRange(application, otherApplication); await seed.SaveChangesAsync(); applicationId = application.Id; otherApplicationId = otherApplication.Id;
        }
        await using var app = await HostAsync(); using var owner = Client(app, scenario.Owner);
        using var create = await owner.PostAsJsonAsync(Route, Payload()); var item = (await create.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!;
        using var upload = await UploadEvidence(owner, item); item = (await upload.Content.ReadFromJsonAsync<WorkExperienceDto>(Json))!; var evidenceId = item.Evidence[0].Id;
        var candidatePath = $"/api/Jobs/{scenario.JobId}/applications/{applicationId}/work-experiences/{item.Id}/evidence/{evidenceId}/access";
        using var recruiterClient = Client(app, recruiter, "RECRUITER");
        using var allowed = await recruiterClient.GetAsync(candidatePath); Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.True(allowed.Headers.CacheControl?.NoStore); Assert.Equal(scenario.Owner, _evidenceStorage.LastSignedOwner);
        using var forbidden = Client(app, "another-recruiter", "RECRUITER");
        using var denied = await forbidden.GetAsync(candidatePath); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var otherOwner = Client(app, other.Owner);
        using var privateRead = await otherOwner.GetAsync($"{Route}/{item.Id}/evidence/{evidenceId}/access"); Assert.Equal(HttpStatusCode.NotFound, privateRead.StatusCode);
        using var forgedUpload = await UploadEvidence(otherOwner, item); Assert.Equal(HttpStatusCode.NotFound, forgedUpload.StatusCode);
        using var forgedDelete = await otherOwner.DeleteAsync($"{Route}/{item.Id}/evidence/{evidenceId}?version={item.Version}"); Assert.Equal(HttpStatusCode.NotFound, forgedDelete.StatusCode);
        using var wrongApplication = await recruiterClient.GetAsync(candidatePath.Replace($"applications/{applicationId}/", "applications/999999/")); Assert.Equal(HttpStatusCode.NotFound, wrongApplication.StatusCode);
        using var anotherApplicant = await recruiterClient.GetAsync(candidatePath.Replace($"applications/{applicationId}/", $"applications/{otherApplicationId}/")); Assert.Equal(HttpStatusCode.NotFound, anotherApplicant.StatusCode);
        using var roleRejected = await owner.GetAsync(candidatePath); Assert.Equal(HttpStatusCode.Forbidden, roleRejected.StatusCode);
        await using var context = database.Context();
        var detail = (await new GetRecruiterCandidateDetailHandler(new RecruiterUser(recruiter), new JobRepository(context),
                new ApplicationRepository(context), new CandidateScoringSettingsRepository(context))
            .HandleAsync(new(scenario.JobId, applicationId))).Value;
        Assert.Single(Assert.Single(detail.WorkExperiences).Evidence); Assert.Equal(0, detail.CompletedShiftsCount);
        Assert.DoesNotContain("private-reference", JsonSerializer.Serialize(detail));
        var profiles = new JobSeekerRepository(context);
        var workspace = (await new CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace.GetMyProfileWorkspaceHandler(new User(scenario.Owner), profiles).HandleAsync(new())).Value;
        var preview = (await new CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview.GetMyPublicProfilePreviewHandler(new User(scenario.Owner), profiles).HandleAsync(new())).Value;
        Assert.Single(Assert.Single(workspace.WorkExperiences).Evidence); Assert.Single(Assert.Single(preview.WorkExperiences).Evidence);
        Assert.DoesNotContain("private-reference", JsonSerializer.Serialize(preview));
    }

    [ApplicationMySqlTheory]
    [InlineData(null, 401)]
    [InlineData("RECRUITER", 403)]
    [InlineData("MANAGER", 403)]
    [InlineData("ADMIN", 403)]
    public async Task EvidenceOwnerEndpointsEnforceRoleBeforeStorage(string? role, int status)
    {
        var scenario = await database.SeedAsync(); await using var app = await HostAsync(); using var client = Client(app, scenario.Owner, role);
        using var get = await client.GetAsync(Route + "/1/evidence/1/access");
        using var delete = await client.DeleteAsync(Route + "/1/evidence/1?version=" + Guid.NewGuid());
        using var upload = await UploadEvidence(client, new(1, "Role", "Org", CampusJob.Domain.Enums.EmploymentType.Other, Start, null, true, null, null, DateTime.UtcNow, DateTime.UtcNow, Guid.NewGuid()));
        Assert.All(new[] { get, delete, upload }, response => Assert.Equal(status, (int)response.StatusCode)); Assert.Equal(0, _evidenceStorage.Uploads);
    }
    private async Task RunCleanup()
    {
        await using var context = database.Context();
        await new CleanupWorkExperienceEvidenceHandler(new WorkExperienceEvidenceRepository(context), _evidenceStorage, new EfUnitOfWork(context), new Clock(), NullLogger<CleanupWorkExperienceEvidenceHandler>.Instance).HandleAsync();
    }
    private sealed record RecruiterUser(string UserId) : CampusJob.Application.Abstractions.Common.ICurrentUser
    { public bool IsAuthenticated => true; public string? Email => null; public string? Role => "RECRUITER"; }
    private sealed class EvidenceStorage : IWorkExperienceEvidenceStorage
    {
        public int Uploads, Deletes, ExpectedUploads; public bool DeleteFails; public string? LastSignedOwner;
        public bool BlockUpload;
        public readonly TaskCompletionSource UploadReached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource ReleaseUpload = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _bothUploaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> UploadAsync(Stream content, string format, string owner, long experienceId, CancellationToken cancellationToken = default)
        {
            var count = Interlocked.Increment(ref Uploads);
            if (BlockUpload) { UploadReached.TrySetResult(); await ReleaseUpload.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken); }
            if (ExpectedUploads > 0) { if (count >= ExpectedUploads) _bothUploaded.TrySetResult(); await _bothUploaded.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken); }
            return "private-reference-" + Guid.NewGuid().ToString("N");
        }
        public Task DeleteAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default)
        { if (DeleteFails) throw new HttpRequestException(); Interlocked.Increment(ref Deletes); return Task.CompletedTask; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default)
        { LastSignedOwner = owner; return Task.FromResult(new ProtectedDocumentAccess("https://example.test/signed", DateTime.UtcNow.AddMinutes(5))); }
    }
}
