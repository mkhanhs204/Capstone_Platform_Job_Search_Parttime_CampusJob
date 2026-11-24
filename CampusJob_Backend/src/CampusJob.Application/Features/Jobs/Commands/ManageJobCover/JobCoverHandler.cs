using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Commands.ManageJobCover;

public sealed class JobCoverHandler(
    ICurrentUser currentUser,
    IJobRepository jobs,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    ILogger<JobCoverHandler> logger)
{
    public const int MaxFileSize = 5 * 1024 * 1024;

    public async Task<string> UploadAsync(long jobId, Stream stream, string? contentType, long length,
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

        using var image = new MemoryStream(bytes, 0, bytesRead, writable: false);
        // Keep a flat public ID so the existing storage adapter can delete by URL.
        var imageUrl = await storage.UploadFileAsync(
            image,
            $"job-cover-{job.Id}-{Guid.NewGuid():N}{detected.Value.Extension}",
            detected.Value.NormalizedContentType,
            cancellationToken);
        if (imageUrl.Length > 2048 || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Image storage returned an invalid job cover URL.");

        var previousUrl = job.CoverImageUrl;
        job.CoverImageUrl = imageUrl;
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            job.CoverImageUrl = previousUrl;
            await DeleteStoredCoverAsync(jobId, imageUrl);
            throw;
        }

        await DeleteStoredCoverAsync(jobId, previousUrl);
        return imageUrl;
    }

    public async Task RemoveAsync(long jobId, CancellationToken cancellationToken = default)
    {
        var job = await GetEditableJobAsync(jobId, cancellationToken);
        var previousUrl = job.CoverImageUrl;
        if (previousUrl is null)
            return;

        job.CoverImageUrl = null;
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            job.CoverImageUrl = previousUrl;
            throw;
        }

        await DeleteStoredCoverAsync(jobId, previousUrl);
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
