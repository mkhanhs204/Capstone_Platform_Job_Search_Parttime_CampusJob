using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public class WorkExperienceEvidenceTests
{
    public static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jZl8AAAAASUVORK5CYII=");
    private static UploadWorkExperienceEvidenceCommand Command(Guid version) => new(1, version, new MemoryStream(Png), "proof.png", "image/png", Png.Length);

    [Theory]
    [InlineData("x.svg", "image/svg+xml")]
    [InlineData("x.png", "image/jpeg")]
    [InlineData("x.jpg", "image/png")]
    [InlineData("x.exe", "image/png")]
    public void RejectsMismatchedExtensionsAndUnsupportedTypes(string name, string type)
    {
        var error = Assert.Throws<AppException>(() => new WorkExperienceEvidenceValidator().Validate(Command(Guid.NewGuid()) with { FileName = name, ContentType = type }));
        Assert.Same(ErrorCode.WorkExperienceEvidenceFormatInvalid, error.ErrorCode);
    }
    [Theory]
    [InlineData("jpg", "image/jpeg", ".jpeg")]
    [InlineData("png", "image/png", ".png")]
    [InlineData("webp", "image/webp", ".webp")]
    public void AcceptsApprovedTypeAndNormalizesBrowserPath(string format, string type, string extension)
    {
        var result = new WorkExperienceEvidenceValidator().Validate(Command(Guid.NewGuid()) with { FileName = "C:\\fakepath\\proof" + extension, ContentType = type });
        Assert.Equal(format, result.Format); Assert.Equal("proof" + extension, result.Name);
    }
    [Fact]
    public async Task RejectsSpoofedContentLengthAndActualOversize()
    {
        var validator = new WorkExperienceEvidenceValidator();
        var command = Command(Guid.NewGuid());
        Assert.Same(ErrorCode.WorkExperienceEvidenceFormatInvalid, (await Assert.ThrowsAsync<AppException>(() =>
            validator.ReadAsync(command with { Length = 1 }, "png", default))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceFormatInvalid, (await Assert.ThrowsAsync<AppException>(() =>
            validator.ReadAsync(command with { Content = new MemoryStream("<script>html</script>"u8.ToArray()), Length = 21 }, "png", default))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceTooLarge, (await Assert.ThrowsAsync<AppException>(() =>
            validator.ReadAsync(command with { Content = new MemoryStream(new byte[WorkExperienceEvidenceValidator.MaxBytes + 1]), Length = 1 }, "png", default))).ErrorCode);
    }
    [Fact]
    public void RejectsMissingEmptyOversizeAndInvalidFileName()
    {
        var validator = new WorkExperienceEvidenceValidator(); var command = Command(Guid.NewGuid());
        Assert.Same(ErrorCode.WorkExperienceEvidenceFileRequired, Assert.Throws<AppException>(() => validator.Validate(command with { Content = null })).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceFileRequired, Assert.Throws<AppException>(() => validator.Validate(command with { Length = 0 })).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceTooLarge, Assert.Throws<AppException>(() => validator.Validate(command with { Length = WorkExperienceEvidenceValidator.MaxBytes + 1L })).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceNameInvalid, Assert.Throws<AppException>(() => validator.Validate(command with { FileName = "pro\nof.png" })).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceNameInvalid, Assert.Throws<AppException>(() => validator.Validate(command with { FileName = new string('a', 256) })).ErrorCode);
    }
    [Theory]
    [InlineData("save", true)]
    [InlineData("recheck", true)]
    [InlineData("commit", false)]
    [InlineData("rollback", false)]
    public async Task FailedPersistenceCompensatesOnlyWhenRollbackIsConfirmedBeforeCommit(string failure, bool shouldDelete)
    {
        var item = JobSeekerWorkExperience.Create("owner", "Role", "Org", EmploymentType.PartTime, new(2025, 1, 1), null, true, null, null, DateTime.UtcNow);
        item.Id = 1; var version = item.Version;
        var repository = MediaTestRepositoryProxy.Create<IJobSeekerWorkExperienceRepository>((method, _) =>
        {
            if (method.Name == nameof(IJobSeekerWorkExperienceRepository.GetOwnedForUpdateAsync) && failure == "recheck")
                item.TouchEvidence(DateTime.UtcNow);
            return Task.FromResult<JobSeekerWorkExperience?>(item);
        });
        var evidence = MediaTestRepositoryProxy.Create<IWorkExperienceEvidenceRepository>((_, _) => null);
        var unit = new Unit(failure); var storage = new Storage();
        var handler = new UploadWorkExperienceEvidenceHandler(new User(), repository, evidence, storage, unit,
            new Clock(), new WorkExperienceValidator(), new WorkExperienceEvidenceValidator(), NullLogger<UploadWorkExperienceEvidenceHandler>.Instance);
        await Assert.ThrowsAnyAsync<Exception>(() => handler.HandleAsync(Command(version)));
        Assert.Equal(1, storage.Uploads); Assert.Equal(shouldDelete ? 1 : 0, storage.Deletes);
        Assert.True(unit.RollbackAttempted);
    }
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public async Task OwnershipAndLimitAreCheckedBeforeCallingStorage(bool owned, int existing)
    {
        var item = JobSeekerWorkExperience.Create("owner", "Role", "Org", EmploymentType.Other, new(2025, 1, 1), null, true, null, null, DateTime.UtcNow);
        for (var index = 0; index < existing; index++) item.Evidence.Add(new());
        var repository = MediaTestRepositoryProxy.Create<IJobSeekerWorkExperienceRepository>((_, _) => Task.FromResult(owned ? item : null));
        var storage = new Storage();
        var handler = new UploadWorkExperienceEvidenceHandler(new User(), repository, null!, storage, new Unit(""), new Clock(), new(), new(), NullLogger<UploadWorkExperienceEvidenceHandler>.Instance);
        Assert.Same(owned ? ErrorCode.WorkExperienceEvidenceLimit : ErrorCode.WorkExperienceNotFound,
            (await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(Command(item.Version)))).ErrorCode);
        Assert.Equal(0, storage.Uploads);
    }
    private sealed record User : ICurrentUser { public string UserId => "owner"; public bool IsAuthenticated => true; public string? Email => null; public string? Role => "JOBSEEKER"; }
    private sealed class Clock : IClock { public DateTime UtcNow => DateTime.UtcNow; }
    private sealed class Storage : IWorkExperienceEvidenceStorage
    {
        public int Uploads, Deletes;
        public Task<string> UploadAsync(Stream content, string format, string owner, long experienceId, CancellationToken cancellationToken = default) { Uploads++; return Task.FromResult("private-reference"); }
        public Task DeleteAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default) { Deletes++; return Task.CompletedTask; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private sealed class Unit(string failure) : IUnitOfWork
    {
        public bool RollbackAttempted;
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => failure is "save" or "rollback" ? throw new InvalidOperationException() : Task.FromResult(1);
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => failure == "commit" ? throw new InvalidOperationException() : Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { RollbackAttempted = true; return failure == "rollback" ? throw new InvalidOperationException() : Task.CompletedTask; }
    }
}
