using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Report.Commands.UploadEvidenceImage;

public sealed class UploadReportEvidenceImageHandler(IFileStorage storage)
{
    public const int MaxFileSize = 5 * 1024 * 1024;

    public async Task<Result<string>> HandleAsync(
        Stream fileStream,
        string? contentType,
        long fileLength,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);

        if (fileLength <= 0 || fileLength > MaxFileSize)
            throw new ValidationException("File", "Ảnh bằng chứng phải có dung lượng từ 1 byte đến 5 MB.");

        var bytes = new byte[(int)fileLength + 1];
        var bytesRead = await fileStream.ReadAtLeastAsync(bytes, bytes.Length, false, cancellationToken);
        var detected = DetectImageFormat(bytes.AsSpan(0, bytesRead), contentType);
        if (bytesRead != fileLength || detected is null)
            throw new ValidationException("File", "Chỉ hỗ trợ định dạng ảnh JPEG, PNG hoặc WebP hợp lệ.");

        using var image = new MemoryStream(bytes, 0, bytesRead, writable: false);
        var storageFileName = $"reports/evidence/{currentUserId}/{Guid.NewGuid():N}{detected.Value.Extension}";
        var imageUrl = await storage.UploadFileAsync(
            image,
            storageFileName,
            detected.Value.NormalizedContentType,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(imageUrl) ||
            imageUrl.Length > ReportEvidenceSerializer.MaxImageUrlLength ||
            !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new AppException(ErrorCode.MediaUploadFailed);
        }

        return Result<string>.Success(imageUrl);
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
}
