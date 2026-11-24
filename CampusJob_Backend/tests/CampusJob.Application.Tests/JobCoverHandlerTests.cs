using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.ManageJobCover;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public sealed class JobCoverHandlerTests
{
    private const string PreviousUrl = "https://images.example.test/job-cover-old.png";
    private const string NewUrl = "https://images.example.test/job-cover-new.png";
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private readonly Job _job = new() { Id = 1, RecruiterId = "owner", CoverImageUrl = PreviousUrl };
    private readonly List<string> _operations = [];

    [Fact]
    public async Task Upload_ReplacesCoverBeforeDeletingPreviousImage()
    {
        var handler = CreateHandler();
        using var image = new MemoryStream(PngHeader);

        Assert.Equal(NewUrl, await handler.UploadAsync(_job.Id, image, "image/png", image.Length));

        Assert.Equal(NewUrl, _job.CoverImageUrl);
        Assert.Equal(["upload", "save", $"delete:{PreviousUrl}"], _operations);
    }

    [Fact]
    public async Task Upload_CleansUpNewImageWhenDatabaseSaveFails()
    {
        var handler = CreateHandler(failSave: true);
        using var image = new MemoryStream(PngHeader);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.UploadAsync(_job.Id, image, "image/png", image.Length));

        Assert.Equal(PreviousUrl, _job.CoverImageUrl);
        Assert.Equal(["upload", "save", $"delete:{NewUrl}"], _operations);
    }

    [Fact]
    public async Task Upload_RejectsImageWithMismatchedFileSignature()
    {
        var handler = CreateHandler();
        using var image = new MemoryStream(PngHeader);

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.UploadAsync(_job.Id, image, "image/jpeg", image.Length));

        Assert.Equal(PreviousUrl, _job.CoverImageUrl);
        Assert.Empty(_operations);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(JobCoverHandler.MaxFileSize + 1)]
    public async Task Upload_RejectsInvalidFileSizeBeforeStorage(int length)
    {
        var handler = CreateHandler();

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.UploadAsync(_job.Id, Stream.Null, "image/png", length));

        Assert.Empty(_operations);
    }

    [Fact]
    public async Task Upload_RejectsRecruiterWhoDoesNotOwnJob()
    {
        var handler = CreateHandler(recruiterId: "another-recruiter");
        using var image = new MemoryStream(PngHeader);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            handler.UploadAsync(_job.Id, image, "image/png", image.Length));

        Assert.Equal(ErrorCode.JobForbidden, error.ErrorCode);
        Assert.Empty(_operations);
    }

    [Fact]
    public async Task Remove_IsIdempotentAndDeletesOnlyAfterSaving()
    {
        var handler = CreateHandler();

        await handler.RemoveAsync(_job.Id);
        await handler.RemoveAsync(_job.Id);

        Assert.Null(_job.CoverImageUrl);
        Assert.Equal(["save", $"delete:{PreviousUrl}"], _operations);
    }

    [Fact]
    public async Task Remove_KeepsPreviousImageWhenDatabaseSaveFails()
    {
        var handler = CreateHandler(failSave: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.RemoveAsync(_job.Id));

        Assert.Equal(PreviousUrl, _job.CoverImageUrl);
        Assert.Equal(["save"], _operations);
    }

    [Fact]
    public async Task Remove_RejectsClosedJob()
    {
        _job.Status = JobStatus.Closed;
        var handler = CreateHandler();

        var error = await Assert.ThrowsAsync<AppException>(() => handler.RemoveAsync(_job.Id));

        Assert.Equal(ErrorCode.JobStatusNotEditable, error.ErrorCode);
        Assert.Empty(_operations);
    }

    [Fact]
    public async Task Upload_RejectsTimeExpiredOpenJobAndModerationRejectedJob()
    {
        _job.Status = JobStatus.Open;
        _job.ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5);
        var handler = CreateHandler();
        using var image = new MemoryStream(PngHeader);

        var expiredErr = await Assert.ThrowsAsync<AppException>(() =>
            handler.UploadAsync(_job.Id, image, "image/png", image.Length));
        Assert.Equal(ErrorCode.JobStatusNotEditable, expiredErr.ErrorCode);

        _job.ExpiredAtUtc = DateTime.UtcNow.AddDays(3);
        _job.ManagerModerationStatus = JobManagerModerationStatus.Rejected;
        using var image2 = new MemoryStream(PngHeader);

        var rejectedErr = await Assert.ThrowsAsync<AppException>(() =>
            handler.UploadAsync(_job.Id, image2, "image/png", image2.Length));
        Assert.Equal(ErrorCode.JobStatusNotEditable, rejectedErr.ErrorCode);
        Assert.Empty(_operations);
    }

    [Fact]
    public async Task UploadAndRemove_RejectOpenJobWithApplicationsUnlessChangesRequested()
    {
        _job.Status = JobStatus.Open;
        _job.ExpiredAtUtc = DateTime.UtcNow.AddDays(3);
        _job.Applications.Add(new Domain.Entities.Application { Id = 10, JobId = _job.Id, JobSeekerId = "seeker-1" });
        var handler = CreateHandler();

        using var image = new MemoryStream(PngHeader);
        var uploadErr = await Assert.ThrowsAsync<AppException>(() =>
            handler.UploadAsync(_job.Id, image, "image/png", image.Length));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, uploadErr.ErrorCode);

        var removeErr = await Assert.ThrowsAsync<AppException>(() =>
            handler.RemoveAsync(_job.Id));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, removeErr.ErrorCode);
        Assert.Empty(_operations);

        // When Manager requests changes (CHANGES_REQUESTED), cover image editing is allowed even if job has applications.
        _job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        using var image2 = new MemoryStream(PngHeader);
        Assert.Equal(NewUrl, await handler.UploadAsync(_job.Id, image2, "image/png", image2.Length));
        Assert.Equal(NewUrl, _job.CoverImageUrl);
    }

    private JobCoverHandler CreateHandler(string recruiterId = "owner", bool failSave = false) =>
        new(new RecruiterUser(recruiterId), new JobRepositoryStub(_job), new UnitOfWorkStub(_operations, failSave),
            new StorageStub(_operations), NullLogger<JobCoverHandler>.Instance);

    private sealed record RecruiterUser(string UserId) : ICurrentUser
    {
        public string? Email => null;
        public string Role => "RECRUITER";
        public bool IsAuthenticated => true;
    }

    private sealed class JobRepositoryStub(Job job) : IJobRepository
    {
        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Job?>(id == job.Id ? job : null);
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Job?>(id == job.Id ? job : null);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Job value, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpdateAsync(Job value, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class UnitOfWorkStub(List<string> operations, bool failSave) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            operations.Add("save");
            return failSave ? Task.FromException<int>(new InvalidOperationException("Save failed.")) : Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class StorageStub(List<string> operations) : IFileStorage
    {
        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType,
            CancellationToken cancellationToken = default)
        {
            operations.Add("upload");
            Assert.StartsWith("job-cover-1-", fileName);
            Assert.EndsWith(".png", fileName);
            Assert.Equal(0, fileStream.Position);
            return Task.FromResult(NewUrl);
        }

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
        {
            operations.Add($"delete:{fileUrl}");
            return Task.CompletedTask;
        }
    }
}
