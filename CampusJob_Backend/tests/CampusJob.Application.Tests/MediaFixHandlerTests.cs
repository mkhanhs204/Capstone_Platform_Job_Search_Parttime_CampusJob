using System.Reflection;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

public class MediaFixHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CandidateCvAccessSignsThePersistedSnapshotForTheSeekerAfterCheckingJobOwnership(bool download)
    {
        var storage = new DocumentStorage();
        using var cancellation = new CancellationTokenSource();
        var handler = CvHandler(storage);
        var result = (await handler.HandleAsync(new(10, 20, download), cancellation.Token)).Value;
        Assert.Equal("https://api.cloudinary.com/signed", result.AccessUrl);
        Assert.Equal("seeker", storage.Owner);
        Assert.Equal("immutable-snapshot", storage.Reference);
        Assert.Equal(download, storage.Download);
        Assert.Equal(cancellation.Token, storage.Token);
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("missing-job")]
    [InlineData("foreign-job")]
    [InlineData("case-changed-owner")]
    [InlineData("missing-application")]
    [InlineData("foreign-application")]
    [InlineData("wrong-id")]
    [InlineData("no-cv")]
    public async Task InvalidCandidateCvRequestsCannotReachTheSigner(string condition)
    {
        var storage = new DocumentStorage();
        var handler = CvHandler(storage, condition);
        var error = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new(10, 20)));
        var expected = condition switch
        {
            "anonymous" => ErrorCode.AuthenticationRequired, "missing-job" => ErrorCode.JobNotFound,
            "foreign-job" or "case-changed-owner" => ErrorCode.JobForbidden,
            "no-cv" => ErrorCode.ApplicationCvSnapshotNotFound, _ => ErrorCode.ApplicationNotFound
        };
        Assert.Same(expected, error.ErrorCode);
        Assert.Equal(0, storage.Calls);
    }

    private static GetRecruiterCandidateCvAccessHandler CvHandler(DocumentStorage storage, string condition = "valid")
    {
        Job? job = condition == "missing-job" ? null : new() { Id = 10,
            RecruiterId = condition == "foreign-job" ? "other" : condition == "case-changed-owner" ? "RECRUITER" : "recruiter" };
        CampusJob.Domain.Entities.Application? application = condition == "missing-application" ? null : new()
        { Id = condition == "wrong-id" ? 21 : 20, JobId = condition == "foreign-application" ? 11 : 10,
            JobSeekerId = "seeker", CvSnapshotUrl = condition == "no-cv" ? null : "immutable-snapshot" };
        var jobs = MediaTestRepositoryProxy.Create<IJobRepository>((method, args) => method.Name == nameof(IJobRepository.GetByIdAsync)
            ? Task.FromResult(job) : throw new InvalidOperationException(method.Name));
        var applications = MediaTestRepositoryProxy.Create<IApplicationRepository>((method, args) =>
        {
            Assert.Equal(nameof(IApplicationRepository.GetCandidateApplicationDetailAsync), method.Name);
            Assert.Equal(10L, args![0]); Assert.Equal(20L, args[1]);
            return Task.FromResult(application);
        });
        return new(new Actor(condition == "anonymous" ? null : "recruiter"), jobs, applications, storage);
    }

    [Fact]
    public async Task AvatarChecksUserBeforeUploadingAndDeletesOldOwnedAssetOnlyAfterCommit()
    {
        var h = new AvatarHarness();
        h.Storage.OnDelete = _ => Assert.True(h.Uow.Committed);
        using var file = new MemoryStream([1, 2, 3]);
        var result = await h.Handler.HandleAsync(new(file, "misleading.mp4", "image/jpeg", 3));
        Assert.Equal(result.Value, h.User!.AvatarUrl);
        Assert.EndsWith(".jpg", h.Storage.FileName);
        Assert.Equal(new[] { h.OriginalUrl }, h.Storage.Deleted);
    }

    [Fact]
    public async Task MissingAvatarUserDoesNotUploadAnyFile()
    {
        var h = new AvatarHarness { User = null };
        using var file = new MemoryStream([1]);
        await Assert.ThrowsAsync<AppException>(() => h.Handler.HandleAsync(new(file, "a.jpg", "image/jpeg", 1)));
        Assert.Equal(0, h.Storage.Uploads);
    }

    [Theory]
    [InlineData("https://other.test/image.jpg")]
    [InlineData("https://res.cloudinary.com/test-cloud/image/upload/users/other/avatar/11111111222233334444555566667777.jpg")]
    [InlineData("https://res.cloudinary.com/test-cloud/image/upload/portfolio/owner/11111111222233334444555566667777.jpg")]
    [InlineData("https://res.cloudinary.com/test-cloud/raw/authenticated/campusjob/cvs/owner/cv.pdf")]
    public async Task AvatarNeverDeletesAnUnrelatedAsset(string previous)
    {
        var h = new AvatarHarness(); h.User!.AvatarUrl = previous;
        using var file = new MemoryStream([1]);
        await h.Handler.HandleAsync(new(file, "a.jpg", "image/jpeg", 1));
        Assert.Empty(h.Storage.Deleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AvatarSaveFailureRollsBackAndCompensatesOnlyNewUploadEvenIfCleanupFails(bool cleanupFails)
    {
        var h = new AvatarHarness();
        var failure = new InvalidOperationException("persistence failure");
        h.Uow.Save = () => throw failure;
        h.Storage.OnDelete = _ => { Assert.True(h.Uow.RolledBack); if (cleanupFails) throw new Exception("cleanup failure"); };
        using var file = new MemoryStream([1]);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => h.Handler.HandleAsync(new(file, "a.jpg", "image/jpeg", 1))));
        Assert.Equal(new[] { h.Storage.NewUrl }, h.Storage.Deleted);
        Assert.DoesNotContain(h.OriginalUrl, h.Storage.Deleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AvatarKeepsFilesWhenCommitOrRollbackIsUncertain(bool rollbackFails)
    {
        var h = new AvatarHarness();
        if (rollbackFails) { h.Uow.Save = () => throw new Exception("save"); h.Uow.Rollback = () => throw new Exception("rollback"); }
        else h.Uow.Commit = () => throw new Exception("commit response lost");
        using var file = new MemoryStream([1]);
        await Assert.ThrowsAsync<Exception>(() => h.Handler.HandleAsync(new(file, "a.jpg", "image/jpeg", 1)));
        Assert.Empty(h.Storage.Deleted);
    }

    [Fact]
    public async Task AvatarUsesTheUrlReadUnderLockRatherThanTheStalePreflightValue()
    {
        var h = new AvatarHarness();
        var latest = h.OriginalUrl.Replace("11111111", "22222222");
        h.OnLock = () => h.User!.AvatarUrl = latest;
        using var file = new MemoryStream([1]);
        await h.Handler.HandleAsync(new(file, "a.jpg", "image/jpeg", 1));
        Assert.Equal(new[] { latest }, h.Storage.Deleted);
    }

    private sealed class AvatarHarness
    {
        public readonly string OriginalUrl = "https://res.cloudinary.com/test-cloud/image/upload/v123/users/owner/avatar/11111111222233334444555566667777.jpg";
        public User? User;
        public readonly FileStorage Storage = new();
        public readonly UnitOfWork Uow = new();
        public Action? OnLock;
        public AvatarHarness() { User = new() { Id = "owner", AvatarUrl = OriginalUrl }; }
        public UploadAvatarHandler Handler => new(MediaTestRepositoryProxy.Create<IUserRepository>((method, args) =>
        {
            if (method.Name == nameof(IUserRepository.GetForAvatarUpdateAsync)) { Assert.True(Uow.Begun); OnLock?.Invoke(); }
            else { Assert.Equal(nameof(IUserRepository.GetByIdWithRoleAsync), method.Name); Assert.Equal(0, Storage.Uploads); }
            return Task.FromResult(User);
        }), Storage, Uow, new Actor("owner"));
    }
    private sealed record Actor(string? UserId) : ICurrentUser
    { public string? Email => null; public string? Role => "RECRUITER"; public bool IsAuthenticated => UserId is not null; }
    private sealed class DocumentStorage : IProtectedDocumentStorage
    {
        public int Calls; public string? Reference, Owner; public bool Download; public CancellationToken Token;
        public Task<string> UploadPdfAsync(Stream content, string owner, CancellationToken token = default) => throw new NotSupportedException();
        public Task DeleteUncommittedAsync(string reference, string owner, CancellationToken token = default) => throw new NotSupportedException();
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, bool download, CancellationToken token = default)
        { Calls++; Reference = reference; Owner = owner; Download = download; Token = token; return Task.FromResult(new ProtectedDocumentAccess("https://api.cloudinary.com/signed", DateTime.UtcNow.AddMinutes(5))); }
    }
    private sealed class FileStorage : IFileStorage
    {
        public int Uploads; public string? FileName;
        public string NewUrl = "https://res.cloudinary.com/test-cloud/image/upload/users/owner/avatar/aaaaaaaa222233334444555566667777.jpg";
        public List<string> Deleted = []; public Action<string>? OnDelete;
        public Task<string> UploadFileAsync(Stream file, string name, string type, CancellationToken token = default)
        { Uploads++; FileName = name; return Task.FromResult(NewUrl); }
        public Task DeleteFileAsync(string url, CancellationToken token = default)
        { Assert.False(token.IsCancellationRequested); Deleted.Add(url); OnDelete?.Invoke(url); return Task.CompletedTask; }
    }
    private sealed class UnitOfWork : IUnitOfWork
    {
        public bool Begun, Committed, RolledBack; public Action? Save, Commit, Rollback;
        public Task BeginTransactionAsync(CancellationToken token = default) { Begun = true; return Task.CompletedTask; }
        public Task<int> SaveChangesAsync(CancellationToken token = default) { Save?.Invoke(); return Task.FromResult(1); }
        public Task CommitTransactionAsync(CancellationToken token = default) { Commit?.Invoke(); Committed = true; return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken token = default) { Rollback?.Invoke(); RolledBack = true; return Task.CompletedTask; }
    }
}

// Fail on unexpected repository calls, while avoiding irrelevant interface implementations in focused tests.
public class MediaTestRepositoryProxy : DispatchProxy
{
    private Func<MethodInfo, object?[]?, object?> _invoke = null!;
    public static T Create<T>(Func<MethodInfo, object?[]?, object?> invoke) where T : class
    { var result = Create<T, MediaTestRepositoryProxy>(); ((MediaTestRepositoryProxy)(object)result)._invoke = invoke; return result; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _invoke(targetMethod!, args);
}
