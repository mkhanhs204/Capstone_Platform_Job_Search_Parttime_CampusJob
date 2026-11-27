using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Commands.ManageJobCover;

public sealed record JobCoverUploadResult(
    string CoverImageUrl,
    string AiModerationStatus,
    string ManagerModerationStatus,
    bool IsHidden,
    string? ModerationSummary);

public sealed class JobCoverHandler(
    ICurrentUser currentUser,
    IJobRepository jobs,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    ILogger<JobCoverHandler> logger,
    AnalyzeJobHandler? analyzeJobHandler = null,
    IContentModerationPolicyRepository? moderationPolicies = null,
    IModerationNotificationService? moderationNotifications = null,
    IRecruiterRepository? recruiterRepository = null,
    ISystemAudit? audit = null)
{
    public const int MaxFileSize = 5 * 1024 * 1024;

    public async Task<string> UploadAsync(long jobId, Stream stream, string? contentType, long length,
        CancellationToken cancellationToken = default)
        => (await UploadWithModerationAsync(jobId, stream, contentType, length, cancellationToken)).CoverImageUrl;

    public async Task<JobCoverUploadResult> UploadWithModerationAsync(long jobId, Stream stream, string? contentType, long length,
        CancellationToken cancellationToken = default)
    {
        var job = await GetEditableJobAsync(jobId, cancellationToken);
        if (length <= 0 || length > MaxFileSize)
            throw new ValidationException("File", "Ảnh bìa phải có dung lượng từ 1 byte đến 5 MB.");

        var bytes = new byte[(int)length + 1];
        var bytesRead = await stream.ReadAtLeastAsync(bytes, bytes.Length, false, cancellationToken);
        var detected = DetectImageFormat(bytes.AsSpan(0, bytesRead), contentType);
        if (bytesRead != length || detected is null)
            throw new ValidationException("File", "Chọn ảnh JPEG, PNG hoặc WebP hợp lệ.");

        var imageBytes = new byte[bytesRead];
        Buffer.BlockCopy(bytes, 0, imageBytes, 0, bytesRead);

        using var image = new MemoryStream(imageBytes, writable: false);
        // Keep a flat public ID so the existing storage adapter can delete by URL.
        var imageUrl = await storage.UploadFileAsync(
            image,
            $"job-cover-{job.Id}-{Guid.NewGuid():N}{detected.Value.Extension}",
            detected.Value.NormalizedContentType,
            cancellationToken);
        if (imageUrl.Length > 2048 || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Image storage returned an invalid job cover URL.");

        var previousUrl = job.CoverImageUrl;
        var previousAiStatus = job.AiModerationStatus;
        var previousManagerStatus = job.ManagerModerationStatus;
        var previousConfidence = job.AiConfidenceScore;
        var previousResultJson = job.AiModerationResultJson;
        var previousIsHidden = job.IsHidden;
        var previousFeaturedScore = job.FeaturedScore;
        var previousFeaturedUpdatedAt = job.FeaturedScoreUpdatedAtUtc;

        job.CoverImageUrl = imageUrl;

        string? moderationSummary = null;
        bool shouldNotifyManagerPending = false;
        bool shouldNotifyManagerAutoApproved = false;
        AiModerationFailureInfo? geminiFailure = null;

        if (job.Status == JobStatus.Open && analyzeJobHandler is not null)
        {
            var wasAiHeld = previousAiStatus is JobAiModerationStatus.Pending or JobAiModerationStatus.Flagged;
            var wasChangesRequested = previousManagerStatus == JobManagerModerationStatus.ChangesRequested;

            try
            {
                var analysisResult = await analyzeJobHandler.HandleAsync(
                    JobAiModeration.CreateCommand(job, [new AiModerationImage(imageBytes, detected.Value.NormalizedContentType)]),
                    job.RecruiterId,
                    cancellationToken);

                if (analysisResult.Value.Status == AiAnalysisStatus.Failed)
                {
                    geminiFailure = AiModerationFailureDiagnostics.FromFailedResult(analysisResult.Value);
                    moderationSummary = AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure);
                    JobAiModeration.HoldModerationUnavailableForManager(job, moderationSummary, geminiFailure.ErrorCode);
                    shouldNotifyManagerPending = true;
                }
                else
                {
                    await JobAiModeration.ApplyResultAsync(
                        job,
                        analysisResult.Value,
                        moderationPolicies,
                        cancellationToken,
                        clearPendingHoldOnClean: wasAiHeld && !wasChangesRequested,
                        convertBlockedToFlagged: true,
                        hideOnFindings: true);

                    // Bảo toàn luồng duyệt thủ công nếu Manager đã yêu cầu sửa hoặc đang chờ duyệt thủ công (không phải do AI giữ)
                    if (wasChangesRequested || (!wasAiHeld && previousManagerStatus == JobManagerModerationStatus.Pending))
                    {
                        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
                    }
                    else if (!wasAiHeld
                        && previousManagerStatus == JobManagerModerationStatus.Approved
                        && job.AiModerationStatus == JobAiModerationStatus.Approved)
                    {
                        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
                    }

                    await ComputeFeaturedScoreIfPublicAsync(job, cancellationToken);

                    moderationSummary = ExtractSummary(job.AiModerationResultJson) ?? analysisResult.Value.Summary;
                    shouldNotifyManagerPending = job.ManagerModerationStatus == JobManagerModerationStatus.Pending;
                    shouldNotifyManagerAutoApproved = previousAiStatus == JobAiModerationStatus.Flagged
                        && previousManagerStatus == JobManagerModerationStatus.Pending
                        && job.ManagerModerationStatus == JobManagerModerationStatus.NotRequired
                        && job.AiModerationStatus == JobAiModerationStatus.Approved;
                }
            }
            catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
            {
                // Fail-closed: nếu AI tạm gián đoạn khi kiểm tra ảnh bìa thì giữ tin lại cho Quản lý duyệt thủ công.
                logger.LogWarning(ex, "AI moderation unavailable while scanning cover image for job {JobId}; holding job for manager review.", jobId);
                geminiFailure = AiModerationFailureDiagnostics.Describe(ex);
                moderationSummary = $"AI kiểm duyệt (Gemini) tạm thời gián đoạn khi kiểm tra ảnh bìa ({geminiFailure.ErrorCode}) — tin được giữ lại để Quản lý duyệt thủ công.";
                JobAiModeration.HoldModerationUnavailableForManager(job, moderationSummary, geminiFailure.ErrorCode);
                shouldNotifyManagerPending = true;
            }
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            job.CoverImageUrl = previousUrl;
            job.AiModerationStatus = previousAiStatus;
            job.ManagerModerationStatus = previousManagerStatus;
            job.AiConfidenceScore = previousConfidence;
            job.AiModerationResultJson = previousResultJson;
            job.IsHidden = previousIsHidden;
            job.FeaturedScore = previousFeaturedScore;
            job.FeaturedScoreUpdatedAtUtc = previousFeaturedUpdatedAt;
            await DeleteStoredCoverAsync(jobId, imageUrl);
            throw;
        }

        await DeleteStoredCoverAsync(jobId, previousUrl);

        if (moderationNotifications is not null)
        {
            try
            {
                if (shouldNotifyManagerPending)
                {
                    await moderationNotifications.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                    await moderationNotifications.NotifyRecruiterJobPendingReviewAsync(job.RecruiterId, job.Id, job.Title, cancellationToken);
                }
                else if (shouldNotifyManagerAutoApproved)
                {
                    await moderationNotifications.NotifyManagersJobUpdatedByRecruiterAsync(
                        job.Id, job.Title, job.AiModerationStatus, job.ManagerModerationStatus, previousManagerStatus, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to notify managers for cover moderation update on job {JobId}.", jobId);
            }
        }

        if (geminiFailure is not null)
        {
            await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                audit,
                moderationNotifications,
                "JOB",
                job.Id,
                job.Title,
                "UploadJobCover",
                job.RecruiterId,
                geminiFailure,
                cancellationToken);
        }

        return new JobCoverUploadResult(
            CoverImageUrl: imageUrl,
            AiModerationStatus: job.AiModerationStatus.ToString().ToUpperInvariant(),
            ManagerModerationStatus: ToManagerStatusCode(job.ManagerModerationStatus),
            IsHidden: job.IsHidden,
            ModerationSummary: moderationSummary);
    }

    private static string ToManagerStatusCode(JobManagerModerationStatus status) => status switch
    {
        JobManagerModerationStatus.Pending => "PENDING",
        JobManagerModerationStatus.Approved => "APPROVED",
        JobManagerModerationStatus.Rejected => "REJECTED",
        JobManagerModerationStatus.ChangesRequested => "CHANGES_REQUESTED",
        _ => "NOT_REQUIRED"
    };

    private static string? ExtractSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("Summary", out var s) && s.ValueKind == JsonValueKind.String)
                return s.GetString();
            if (doc.RootElement.TryGetProperty("summary", out var s2) && s2.ValueKind == JsonValueKind.String)
                return s2.GetString();
        }
        catch
        {
            // Ignore malformed JSON
        }
        return null;
    }

    public async Task RemoveAsync(long jobId, CancellationToken cancellationToken = default)
    {
        var job = await GetEditableJobAsync(jobId, cancellationToken);
        var previousUrl = job.CoverImageUrl;
        if (previousUrl is null)
            return;

        var previousAiStatus = job.AiModerationStatus;
        var previousManagerStatus = job.ManagerModerationStatus;
        var previousConfidence = job.AiConfidenceScore;
        var previousResultJson = job.AiModerationResultJson;
        var previousIsHidden = job.IsHidden;
        var previousFeaturedScore = job.FeaturedScore;
        var previousFeaturedUpdatedAt = job.FeaturedScoreUpdatedAtUtc;

        job.CoverImageUrl = null;

        bool shouldNotifyManagerPending = false;
        bool shouldNotifyManagerAutoApproved = false;
        AiModerationFailureInfo? geminiFailure = null;

        if (job.Status == JobStatus.Open
            && analyzeJobHandler is not null
            && previousManagerStatus != JobManagerModerationStatus.ChangesRequested)
        {
            var wasAiHeld = previousAiStatus is JobAiModerationStatus.Pending or JobAiModerationStatus.Flagged;
            try
            {
                var analysisResult = await analyzeJobHandler.HandleAsync(
                    JobAiModeration.CreateCommand(job),
                    job.RecruiterId,
                    cancellationToken);

                if (analysisResult.Value.Status == AiAnalysisStatus.Failed)
                {
                    geminiFailure = AiModerationFailureDiagnostics.FromFailedResult(analysisResult.Value);
                    JobAiModeration.HoldModerationUnavailableForManager(
                        job,
                        $"AI kiểm duyệt (Gemini) tạm thời gián đoạn sau khi xóa ảnh bìa ({geminiFailure.ErrorCode}) — tin được giữ lại để Quản lý duyệt thủ công.",
                        geminiFailure.ErrorCode);
                    shouldNotifyManagerPending = true;
                }
                else
                {
                    await JobAiModeration.ApplyResultAsync(
                        job,
                        analysisResult.Value,
                        moderationPolicies,
                        cancellationToken,
                        clearPendingHoldOnClean: wasAiHeld,
                        convertBlockedToFlagged: true,
                        hideOnFindings: true);

                    if (!wasAiHeld && previousManagerStatus == JobManagerModerationStatus.Pending)
                    {
                        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
                    }
                    else if (!wasAiHeld
                        && previousManagerStatus == JobManagerModerationStatus.Approved
                        && job.AiModerationStatus == JobAiModerationStatus.Approved)
                    {
                        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
                    }

                    await ComputeFeaturedScoreIfPublicAsync(job, cancellationToken);

                    shouldNotifyManagerPending = job.ManagerModerationStatus == JobManagerModerationStatus.Pending;
                    shouldNotifyManagerAutoApproved = previousAiStatus == JobAiModerationStatus.Flagged
                        && previousManagerStatus == JobManagerModerationStatus.Pending
                        && job.ManagerModerationStatus == JobManagerModerationStatus.NotRequired
                        && job.AiModerationStatus == JobAiModerationStatus.Approved;
                }
            }
            catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
            {
                logger.LogWarning(ex, "AI moderation unavailable after removing cover image for job {JobId}; holding job for manager review.", jobId);
                geminiFailure = AiModerationFailureDiagnostics.Describe(ex);
                JobAiModeration.HoldModerationUnavailableForManager(
                    job,
                    $"AI kiểm duyệt (Gemini) tạm thời gián đoạn sau khi xóa ảnh bìa ({geminiFailure.ErrorCode}) — tin được giữ lại để Quản lý duyệt thủ công.",
                    geminiFailure.ErrorCode);
                shouldNotifyManagerPending = true;
            }
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            job.CoverImageUrl = previousUrl;
            job.AiModerationStatus = previousAiStatus;
            job.ManagerModerationStatus = previousManagerStatus;
            job.AiConfidenceScore = previousConfidence;
            job.AiModerationResultJson = previousResultJson;
            job.IsHidden = previousIsHidden;
            job.FeaturedScore = previousFeaturedScore;
            job.FeaturedScoreUpdatedAtUtc = previousFeaturedUpdatedAt;
            throw;
        }

        await DeleteStoredCoverAsync(jobId, previousUrl);

        if (moderationNotifications is not null)
        {
            try
            {
                if (shouldNotifyManagerPending)
                {
                    await moderationNotifications.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                    await moderationNotifications.NotifyRecruiterJobPendingReviewAsync(job.RecruiterId, job.Id, job.Title, cancellationToken);
                }
                else if (shouldNotifyManagerAutoApproved)
                {
                    await moderationNotifications.NotifyManagersJobUpdatedByRecruiterAsync(
                        job.Id, job.Title, job.AiModerationStatus, job.ManagerModerationStatus, previousManagerStatus, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to notify managers after cover image removal on job {JobId}.", jobId);
            }
        }

        if (geminiFailure is not null)
        {
            await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                audit,
                moderationNotifications,
                "JOB",
                job.Id,
                job.Title,
                "RemoveJobCover",
                job.RecruiterId,
                geminiFailure,
                cancellationToken);
        }
    }

    private async Task ComputeFeaturedScoreIfPublicAsync(Job job, CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        if (job.FeaturedScore > 0 || !JobPublicationRules.IsPublic(job, nowUtc))
            return;

        var recruiterProfile = recruiterRepository is not null
            ? await recruiterRepository.GetByIdAsync(job.RecruiterId, cancellationToken)
            : null;
        var isVerifiedRecruiter = recruiterProfile?.IsVerified ?? job.Recruiter?.IsVerified ?? false;
        job.FeaturedScore = FeaturedJobScoring.Compute(
            new FeaturedJobScoringInput(
                job.Urgent,
                job.CreatedAtUtc == default ? nowUtc : job.CreatedAtUtc,
                ValidApplicationCount: 0,
                SaveCount: 0,
                ViewCount: job.ViewCount,
                HasAvailableShift: job.JobType switch
                {
                    JobType.RecurringParttime => job.RecurringShifts.Count > 0,
                    JobType.ProjectDeadline => true,
                    _ => job.JobTimeSlots.Count > 0
                },
                RecruiterIsVerified: isVerifiedRecruiter,
                ConfirmedReportCount: 0,
                PendingReportCount: 0),
            nowUtc,
            new FeaturedJobScoringWeights());
        job.FeaturedScoreUpdatedAtUtc = nowUtc;
    }

    private async Task<Job> GetEditableJobAsync(long jobId, CancellationToken cancellationToken)
    {
        var recruiterId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await jobs.GetWithDetailsByIdAsync(jobId, cancellationToken)
            ?? throw new AppException(ErrorCode.JobNotFound);
        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);
        if (job.Status is JobStatus.Closed or JobStatus.Expired ||
            (job.Status == JobStatus.Open && job.ExpiredAtUtc.HasValue && job.ExpiredAtUtc.Value <= DateTime.UtcNow) ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Rejected ||
            job.AiModerationStatus == JobAiModerationStatus.Rejected)
            throw new AppException(ErrorCode.JobStatusNotEditable);
        if (job.Status == JobStatus.Open &&
            job.Applications.Count > 0 &&
            job.ManagerModerationStatus != JobManagerModerationStatus.ChangesRequested)
            throw new AppException(ErrorCode.AppliedJobCannotBeModified);

        return job;
    }

    private static (string Extension, string NormalizedContentType)? DetectImageFormat(
        ReadOnlySpan<byte> bytes,
        string? contentType)
    {
        var normalized = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        var allowSniff = string.IsNullOrEmpty(normalized) || normalized == "application/octet-stream";

        if ((allowSniff || normalized is "image/jpeg" or "image/jpg") &&
            bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
        {
            return (".jpg", "image/jpeg");
        }

        if ((allowSniff || normalized == "image/png") &&
            bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return (".png", "image/png");
        }

        if ((allowSniff || normalized == "image/webp") &&
            bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8))
        {
            return (".webp", "image/webp");
        }

        return null;
    }

    private async Task DeleteStoredCoverAsync(long jobId, string? imageUrl)
    {
        if (imageUrl is null)
            return;

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await storage.DeleteFileAsync(imageUrl, timeout.Token);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Unable to clean up a stored cover image for job {JobId}.", jobId);
        }
    }
}
