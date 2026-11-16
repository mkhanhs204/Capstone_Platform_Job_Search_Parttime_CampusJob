using System.Security.Cryptography;
using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia;

internal static class PortfolioCreationIdempotency
{
    public static string? NormalizeAndValidateKey(string? rawKey)
    {
        if (rawKey is null) return null;
        var trimmed = rawKey.Trim();
        if (trimmed.Length == 0 ||
            trimmed.Length > JobSeekerPortfolioIdempotencyRecord.IdempotencyKeyMaxLength ||
            trimmed.Any(static ch => char.IsControl(ch) || char.IsWhiteSpace(ch)))
        {
            throw new AppException(ErrorCode.PortfolioIdempotencyKeyInvalid);
        }
        return trimmed;
    }

    public static string ComputeLinkFingerprint(string url, string? caption)
    {
        var canonical = new
        {
            op = "LINK",
            url = url.Trim(),
            caption = NormalizeCaption(caption) ?? string.Empty
        };
        return Sha256Hex(JsonSerializer.SerializeToUtf8Bytes(canonical));
    }

    public static async Task<(Stream UploadStream, string Fingerprint, bool OwnsBufferedStream)>
        PrepareFileUploadAndFingerprintAsync(UploadPortfolioMediaCommand command, CancellationToken cancellationToken)
    {
        Stream uploadStream = command.FileStream;
        var ownsBufferedStream = false;
        if (!uploadStream.CanSeek)
        {
            var buffered = new MemoryStream();
            try
            {
                await uploadStream.CopyToAsync(buffered, cancellationToken);
                buffered.Position = 0;
                uploadStream = buffered;
                ownsBufferedStream = true;
            }
            catch
            {
                await buffered.DisposeAsync();
                throw;
            }
        }
        else
        {
            uploadStream.Position = 0;
        }

        try
        {
            var contentHash = await SHA256.HashDataAsync(uploadStream, cancellationToken);
            uploadStream.Position = 0;
            var canonical = new
            {
                op = "FILE",
                mediaType = command.MediaType.ToString().ToUpperInvariant(),
                contentType = command.ContentType.Trim().ToLowerInvariant(),
                caption = NormalizeCaption(command.Caption) ?? string.Empty,
                contentSha256 = Convert.ToHexString(contentHash).ToLowerInvariant()
            };
            var fingerprint = Sha256Hex(JsonSerializer.SerializeToUtf8Bytes(canonical));
            return (uploadStream, fingerprint, ownsBufferedStream);
        }
        catch
        {
            if (ownsBufferedStream) await uploadStream.DisposeAsync();
            throw;
        }
    }

    public static PortfolioMediaDto ResolveExistingOrThrowConflict(
        JobSeekerPortfolioIdempotencyRecord existing,
        string requestFingerprint)
    {
        if (!string.Equals(existing.RequestFingerprint, requestFingerprint, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.PortfolioIdempotencyConflict);

        return new PortfolioMediaDto(
            existing.MediaId,
            existing.ResponseMediaType,
            existing.ResponseMediaUrl,
            existing.ResponseCaption,
            existing.ResponseDisplayOrder);
    }

    public static JobSeekerPortfolioIdempotencyRecord CreateRecord(
        string jobSeekerId,
        PortfolioCreationOperationType operationType,
        string idempotencyKey,
        string requestFingerprint,
        JobSeekerPortfolioMedia createdMedia) => new()
        {
            JobSeekerId = jobSeekerId,
            OperationType = operationType,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = requestFingerprint,
            MediaId = createdMedia.Id,
            ResponseMediaType = createdMedia.MediaType,
            ResponseMediaUrl = createdMedia.MediaUrl,
            ResponseCaption = createdMedia.Caption,
            ResponseDisplayOrder = createdMedia.DisplayOrder,
            CreatedAtUtc = DateTime.UtcNow
        };

    private static string? NormalizeCaption(string? caption)
    {
        var trimmed = caption?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static string Sha256Hex(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
