using System.Text;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public class UploadCvHandlerTests
{
    private static readonly DateTime Now = new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
    private static byte[] Pdf => Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n");
    private static UploadCvCommand Command(byte[]? bytes = null, string name = "cv.pdf", string type = "application/pdf")
    {
        bytes ??= Pdf;
        return new(new MemoryStream(bytes), name, type, bytes.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upload_ShouldUpsertOneCvWithUtcMetadataAndPreserveOtherProfileData(bool replace)
    {
        var fixture = new Fixture();
        var profile = fixture.Profile!;
        var existing = profile.JobSeekerCv;
        if (!replace) profile.JobSeekerCv = null;
        var snapshot = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = "old-snapshot-reference" };
        profile.Applications.Add(snapshot);
        var result = await fixture.Handler().HandleAsync(Command(name: @"C:\fakepath\CV.PDF"));

        Assert.Equal(!replace, result.Value!.IsCreated);
        Assert.Equal("CV.PDF", result.Value.Cv.OriginalFileName);
        Assert.Equal(Now, result.Value.Cv.UploadedAtUtc);
        Assert.Equal("new-resource", profile.JobSeekerCv!.FileUrl);
        Assert.Equal("owner", profile.JobSeekerCv.JobSeekerId);
        Assert.Same(profile, profile.JobSeekerCv.JobSeeker);
        if (replace) Assert.Same(existing, profile.JobSeekerCv);
        Assert.Equal("intro", profile.SelfIntroduction);
        Assert.Equal(ProfileVisibility.Public, profile.ProfileVisibility);
        Assert.Equal(Now.AddDays(-1), profile.PublishedAtUtc);
        Assert.Equal("old-snapshot-reference", snapshot.CvSnapshotUrl);
        Assert.Empty(fixture.Deleted);
        Assert.Equal(Pdf, fixture.UploadedBytes);
        Assert.Equal(new[] { "read:owner", "upload:owner", "begin", "lock:owner", "save", "commit" }, fixture.Events);
    }

    [Theory]
    [InlineData(false, "owner")]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    public async Task Upload_ShouldCheckIdentityBeforeValidationOrDependencies(bool authenticated, string? id)
    {
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler(new User(id, authenticated))
            .HandleAsync(new(null, null, null, 0)));
        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);
        Assert.Empty(fixture.Events);
    }

    [Fact]
    public async Task Upload_ShouldNotUploadWhenProfileMissing()
    {
        var fixture = new Fixture { Profile = null };
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler().HandleAsync(Command()));
        Assert.Same(ErrorCode.JobSeekerNotFound, error.ErrorCode);
        Assert.Equal(new[] { "read:owner" }, fixture.Events);
    }

    [Theory]
    [InlineData("upload")]
    [InlineData("begin")]
    [InlineData("lock")]
    [InlineData("save")]
    [InlineData("commit")]
    public async Task Upload_ShouldCompensateOnlyBeforeCommitAndNeverDeleteOldResource(string failure)
    {
        var fixture = new Fixture { Failure = failure };
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler().HandleAsync(Command()));
        Assert.DoesNotContain("old-resource", fixture.Deleted);
        Assert.Equal(failure is "begin" or "lock" or "save" ? new[] { "new-resource" } : [], fixture.Deleted);
        if (failure is "save" or "lock")
        {
            Assert.Equal("old-resource", fixture.Profile!.JobSeekerCv!.FileUrl);
            Assert.Contains("rollback", fixture.Events);
        }
    }

    [Theory]
    [InlineData("rollback")]
    [InlineData("cleanup")]
    public async Task RecoveryFailure_ShouldNotHideOriginalErrorOrDeleteACommittedFile(string failure)
    {
        var fixture = new Fixture { Failure = "save", RecoveryFailure = failure };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler().HandleAsync(Command()));
        Assert.Equal("save failed", error.Message);
        Assert.Equal(failure == "cleanup" ? new[] { "new-resource" } : [], fixture.Deleted);
    }

    [Fact]
    public async Task CancelledSave_ShouldUseIndependentRecoveryToken()
    {
        using var cancellation = new CancellationTokenSource();
        var fixture = new Fixture { CancelOnSave = cancellation };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Handler().HandleAsync(Command(), cancellation.Token));
        Assert.Equal(new[] { "new-resource" }, fixture.Deleted);
        Assert.False(fixture.RecoveryTokenWasCancelled);
        Assert.Equal("old-resource", fixture.Profile!.JobSeekerCv!.FileUrl);
    }

    [Theory]
    [InlineData("absent", 2033)]
    [InlineData("empty", 2033)]
    [InlineData("large", 2034)]
    [InlineData("name", 2035)]
    [InlineData("long-name", 2035)]
    [InlineData("control-name", 2035)]
    [InlineData("extension", 2036)]
    [InlineData("mime", 2036)]
    [InlineData("signature", 2036)]
    [InlineData("eof", 2036)]
    [InlineData("version", 2036)]
    [InlineData("length", 2036)]
    public async Task InvalidFiles_ShouldFailBeforeCloudOrWrites(string kind, int code)
    {
        var command = Command();
        command = kind switch
        {
            "absent" => command with { FileStream = null },
            "empty" => command with { Length = 0 },
            "large" => command with { Length = UploadCvValidator.MaxFileBytes + 1L },
            "name" => command with { FileName = " " },
            "long-name" => command with { FileName = new string('a', 252) + ".pdf" },
            "control-name" => command with { FileName = "cv\n.pdf" },
            "extension" => command with { FileName = "cv.exe" },
            "mime" => command with { ContentType = "image/png" },
            "signature" => Command(Encoding.ASCII.GetBytes("not-a-pdf\n%%EOF")),
            "eof" => Command(Encoding.ASCII.GetBytes("%PDF-1.7\ntruncated")),
            "version" => Command(Encoding.ASCII.GetBytes("%PDF-9.9\n%%EOF\n")),
            "length" => command with { Length = 12 },
            _ => command
        };
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler().HandleAsync(command));
        Assert.Equal(code, error.ErrorCode.Code);
        Assert.DoesNotContain(fixture.Events, item => item.StartsWith("upload") || item is "begin" or "save");
    }

    [Theory]
    [InlineData(UploadCvValidator.MaxFileBytes, true)]
    [InlineData(UploadCvValidator.MaxFileBytes + 1, false)]
    public async Task ActualStreamLength_ShouldBeBoundedEvenWhenNotSeekable(int length, bool valid)
    {
        var bytes = new byte[length];
        Pdf.CopyTo(bytes, 0);
        "%%EOF"u8.CopyTo(bytes.AsSpan(length - 5));
        var command = new UploadCvCommand(new NonSeekableStream(bytes), "cv.pdf", "application/pdf", valid ? length : 1);
        var validator = new UploadCvValidator();
        validator.Validate(command);
        if (valid)
        {
            await using var buffered = await validator.ReadValidatedContentAsync(command, default);
            Assert.Equal(length, buffered.Length);
            Assert.Equal(0, buffered.Position);
        }
        else
        {
            var error = await Assert.ThrowsAsync<AppException>(() => validator.ReadValidatedContentAsync(command, default));
            Assert.Same(ErrorCode.CvFileTooLarge, error.ErrorCode);
        }
    }

    [Fact]
    public async Task CancellationBeforeStart_ShouldNotTouchDependencies()
    {
        var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Handler().HandleAsync(Command(), cancellation.Token));
        Assert.Empty(fixture.Events);
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed record User(string? UserId = "owner", bool IsAuthenticated = true) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }

    private sealed class Fixture : IJobSeekerCvRepository, IProtectedDocumentStorage, IUnitOfWork, IClock
    {
        public JobSeeker? Profile { get; set; } = new()
        {
            Id = "owner", SelfIntroduction = "intro", ProfileVisibility = ProfileVisibility.Public, PublishedAtUtc = Now.AddDays(-1)
        };
        public Fixture() => Profile!.SetCurrentCv("old-resource", "old.pdf", Now.AddDays(-1));
        public string? Failure { get; set; }
        public string? RecoveryFailure { get; set; }
        public CancellationTokenSource? CancelOnSave { get; set; }
        public bool RecoveryTokenWasCancelled { get; private set; }
        public List<string> Events { get; } = [];
        public List<string> Deleted { get; } = [];
        public byte[]? UploadedBytes { get; private set; }
        public DateTime UtcNow => Now;
        private JobSeekerCv? _originalCv;
        private string? _originalReference;
        private string? _originalName;
        private DateTime _originalTime;
        public UploadCvHandler Handler(ICurrentUser? user = null) =>
            new(user ?? new User(), this, this, this, this, new(), NullLogger<UploadCvHandler>.Instance);
        private void Fail(string operation)
        {
            Events.Add(operation);
            if (Failure == operation || RecoveryFailure == operation) throw new InvalidOperationException(operation + " failed");
        }
        public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken cancellationToken = default)
        { Events.Add("read:" + id); return Task.FromResult(Profile); }
        public void Remove(JobSeekerCv cv) => Profile!.JobSeekerCv = null;
        public Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken cancellationToken = default)
        { Fail("lock"); Events[^1] = "lock:" + id; return Task.FromResult(Profile); }
        public async Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default)
        {
            Fail("upload"); Events[^1] = "upload:" + ownerId;
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            UploadedBytes = buffer.ToArray();
            return "new-resource";
        }
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default)
        {
            Deleted.Add(resourceReference);
            RecoveryTokenWasCancelled |= cancellationToken.IsCancellationRequested;
            Fail("cleanup"); return Task.CompletedTask;
        }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            Fail("begin");
            _originalCv = Profile?.JobSeekerCv;
            _originalReference = _originalCv?.FileUrl;
            _originalName = _originalCv?.OriginalFileName;
            _originalTime = _originalCv?.UploadedAtUtc ?? default;
            return Task.CompletedTask;
        }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Fail("save");
            CancelOnSave?.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            if (Profile?.JobSeekerCv is { Id: 0 } cv) cv.Id = 10;
            return Task.FromResult(1);
        }
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        { Fail("commit"); return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RecoveryTokenWasCancelled |= cancellationToken.IsCancellationRequested;
            Fail("rollback");
            if (Profile is not null)
            {
                Profile.JobSeekerCv = _originalCv;
                if (_originalCv is not null)
                {
                    _originalCv.FileUrl = _originalReference!;
                    _originalCv.OriginalFileName = _originalName;
                    _originalCv.UploadedAtUtc = _originalTime;
                }
            }
            return Task.CompletedTask;
        }
    }
}
