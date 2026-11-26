using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.ManageJobCover;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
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

    [Fact]
    public async Task UploadWithModeration_PublishesHeldOpenJobWhenTextAndImageAreClean()
    {
        _job.Title = "Nhân viên phục vụ quán cà phê";
        _job.Description = "Pha chế và phục vụ khách hàng theo ca linh hoạt gần trường.";
        _job.Address = "Hòa Lạc, Hà Nội";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Pending;
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub();
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);
        using var image = new MemoryStream(PngHeader);

        var result = await handler.UploadWithModerationAsync(_job.Id, image, "image/png", image.Length);

        Assert.Equal(NewUrl, result.CoverImageUrl);
        Assert.Equal(1, aiClient.Calls);
        Assert.NotNull(aiClient.LastImages);
        var sentImg = Assert.Single(aiClient.LastImages!);
        Assert.Equal("image/png", sentImg.MimeType);
        Assert.Equal(PngHeader, sentImg.Content);
        Assert.Equal(JobAiModerationStatus.Approved, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, _job.ManagerModerationStatus);
        Assert.False(_job.IsHidden);
        Assert.True(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.Equal("APPROVED", result.AiModerationStatus);
        Assert.Equal("NOT_REQUIRED", result.ManagerModerationStatus);
        Assert.False(result.IsHidden);
        Assert.Empty(notifier.PendingJobIds);
    }

    [Fact]
    public async Task UploadWithModeration_HoldsJobForManagerWhenImageViolatesPolicy()
    {
        _job.Title = "Tuyển nhân viên bán hàng";
        _job.Description = "Làm việc theo ca linh hoạt tại cửa hàng.";
        _job.Address = "Hòa Lạc, Hà Nội";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Pending;
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub
        {
            Response = new AiModerationResult(
                AiAnalysisStatus.Success,
                [new AiFinding("SCAM_DEPOSIT", 94m, "Ảnh bìa chứa mã QR yêu cầu chuyển khoản đặt cọc.")],
                "Ảnh bìa có dấu hiệu thu phí đặt cọc.")
        };
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);
        using var image = new MemoryStream(PngHeader);

        var result = await handler.UploadWithModerationAsync(_job.Id, image, "image/png", image.Length);

        Assert.Equal(JobAiModerationStatus.Flagged, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, _job.ManagerModerationStatus);
        Assert.True(_job.IsHidden);
        Assert.False(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.Equal("FLAGGED", result.AiModerationStatus);
        Assert.Equal("PENDING", result.ManagerModerationStatus);
        Assert.True(result.IsHidden);
        Assert.Contains(_job.Id, notifier.PendingJobIds);
    }

    [Fact]
    public async Task UploadWithModeration_ConvertsSafetyBlockedImageIntoManagerPendingHold()
    {
        _job.Title = "Tuyển nhân viên sự kiện";
        _job.Description = "Hỗ trợ tổ chức sự kiện cuối tuần.";
        _job.Address = "Hòa Lạc, Hà Nội";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Pending;
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub
        {
            Response = new AiModerationResult(AiAnalysisStatus.Blocked, [], "The provider blocked the analysis: SAFETY.")
        };
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);
        using var image = new MemoryStream(PngHeader);

        var result = await handler.UploadWithModerationAsync(_job.Id, image, "image/png", image.Length);

        Assert.Equal(JobAiModerationStatus.Flagged, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, _job.ManagerModerationStatus);
        Assert.True(_job.IsHidden);
        Assert.False(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.Contains(_job.Id, notifier.PendingJobIds);
    }

    [Fact]
    public async Task UploadWithModeration_FailsClosedToManagerPendingWhenAiUnavailable()
    {
        _job.Title = "Tuyển gia sư toán";
        _job.Description = "Dạy kèm học sinh lớp 9 buổi tối.";
        _job.Address = "Hòa Lạc, Hà Nội";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Pending;
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub { Failure = new HttpRequestException("Gemini unreachable") };
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);
        using var image = new MemoryStream(PngHeader);

        var result = await handler.UploadWithModerationAsync(_job.Id, image, "image/png", image.Length);

        Assert.Equal(JobAiModerationStatus.Pending, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, _job.ManagerModerationStatus);
        Assert.True(_job.IsHidden);
        Assert.False(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.Equal("PENDING", result.ManagerModerationStatus);
        Assert.Contains(_job.Id, notifier.PendingJobIds);
    }

    [Fact]
    public async Task UploadWithModeration_ClearsAiFlaggedHoldAndPublishes_WhenFlaggedCoverReplacedWithCleanImage()
    {
        _job.Title = "Ca tối phục vụ quán cà phê";
        _job.Description = "Phục vụ đồ uống và hỗ trợ khách tại quán theo ca tối.";
        _job.Address = "Làm việc trực tuyến (Online)";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Flagged;
        _job.AiConfidenceScore = 95m;
        _job.AiModerationResultJson = """{"Summary":"Ảnh bìa vi phạm cờ bạc."}""";
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub();
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);
        using var image = new MemoryStream(PngHeader);

        var result = await handler.UploadWithModerationAsync(_job.Id, image, "image/png", image.Length);

        Assert.Equal(NewUrl, result.CoverImageUrl);
        Assert.Equal(1, aiClient.Calls);
        Assert.Equal(JobAiModerationStatus.Approved, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, _job.ManagerModerationStatus);
        Assert.Null(_job.AiConfidenceScore);
        Assert.False(_job.IsHidden);
        Assert.True(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.Empty(notifier.PendingJobIds);
        Assert.Contains(_job.Id, notifier.UpdatedJobIds);
    }

    [Fact]
    public async Task RemoveAsync_ReRunsAiModerationAndPublishes_WhenFlaggedCoverImageIsRemoved()
    {
        _job.Title = "Ca tối phục vụ quán cà phê";
        _job.Description = "Đón khách, ghi món và hỗ trợ quầy pha chế ca tối.";
        _job.Address = "Làm việc trực tuyến (Online)";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Flagged;
        _job.AiConfidenceScore = 95m;
        _job.AiModerationResultJson = """{"Summary":"Ảnh bìa chứa hình ảnh cờ bạc."}""";
        _job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub();
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);

        await handler.RemoveAsync(_job.Id);

        Assert.Null(_job.CoverImageUrl);
        Assert.Equal(1, aiClient.Calls);
        Assert.Null(aiClient.LastImages);
        Assert.Equal(JobAiModerationStatus.Approved, _job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, _job.ManagerModerationStatus);
        Assert.Null(_job.AiConfidenceScore);
        Assert.False(_job.IsHidden);
        Assert.True(JobPublicationRules.IsPublic(_job, DateTime.UtcNow));
        Assert.DoesNotContain("cờ bạc", _job.AiModerationResultJson ?? string.Empty);
        Assert.Empty(notifier.PendingJobIds);
        Assert.Contains(_job.Id, notifier.UpdatedJobIds);
        Assert.Equal(["save", $"delete:{PreviousUrl}"], _operations);
    }

    [Fact]
    public async Task RemoveAsync_SkipsAiAndPreservesChangesRequested_WhenManagerRequestedChanges()
    {
        _job.Title = "Ca tối phục vụ quán cà phê";
        _job.Description = "Đón khách và phục vụ quán cà phê.";
        _job.Address = "Hòa Lạc, Hà Nội";
        _job.Status = JobStatus.Open;
        _job.AiModerationStatus = JobAiModerationStatus.Flagged;
        _job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        _job.IsHidden = true;

        var aiClient = new JobAiClientStub();
        var notifier = new ModerationNotifierStub();
        var handler = CreateModeratedHandler(aiClient, notifier);

        await handler.RemoveAsync(_job.Id);

        Assert.Null(_job.CoverImageUrl);
        Assert.Equal(0, aiClient.Calls);
        Assert.Equal(JobManagerModerationStatus.ChangesRequested, _job.ManagerModerationStatus);
        Assert.True(_job.IsHidden);
    }

    private JobCoverHandler CreateHandler(string recruiterId = "owner", bool failSave = false) =>
        new(new RecruiterUser(recruiterId), new JobRepositoryStub(_job), new UnitOfWorkStub(_operations, failSave),
            new StorageStub(_operations), NullLogger<JobCoverHandler>.Instance);

    private JobCoverHandler CreateModeratedHandler(JobAiClientStub aiClient, ModerationNotifierStub notifier) =>
        new(new RecruiterUser("owner"), new JobRepositoryStub(_job), new UnitOfWorkStub(_operations, false),
            new StorageStub(_operations), NullLogger<JobCoverHandler>.Instance,
            new AnalyzeJobHandler(aiClient, new AnalyzeJobValidator()),
            moderationPolicies: null,
            moderationNotifications: notifier);

    private sealed class ModerationNotifierStub : IModerationNotificationService
    {
        public List<long> PendingJobIds { get; } = [];
        public List<long> RecruiterPendingJobIds { get; } = [];
        public List<long> UpdatedJobIds { get; } = [];
        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default)
        {
            PendingJobIds.Add(jobId);
            return Task.CompletedTask;
        }
        public Task NotifyManagersJobUpdatedByRecruiterAsync(
            long jobId,
            string jobTitle,
            JobAiModerationStatus aiStatus,
            JobManagerModerationStatus managerStatus,
            JobManagerModerationStatus previousModerationStatus,
            CancellationToken cancellationToken = default)
        {
            UpdatedJobIds.Add(jobId);
            return Task.CompletedTask;
        }
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default)
        {
            RecruiterPendingJobIds.Add(jobId);
            return Task.CompletedTask;
        }
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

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
