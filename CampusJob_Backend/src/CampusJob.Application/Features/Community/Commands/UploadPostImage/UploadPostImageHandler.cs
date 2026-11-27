using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Community.Commands.UploadPostImage;

public record UploadPostImageCommand(Stream FileStream, string FileName, string ContentType, long FileLength);

public class UploadPostImageHandler
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif"
    };

    private readonly IFileStorage _fileStorage;
    private readonly ICurrentUser _currentUser;

    public UploadPostImageHandler(IFileStorage fileStorage, ICurrentUser currentUser)
    {
        _fileStorage = fileStorage;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        UploadPostImageCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!AllowedMimeTypes.Contains(command.ContentType))
            throw new ValidationException("File", "Chỉ hỗ trợ định dạng ảnh JPEG, PNG, WEBP và GIF.");

        // Giới hạn 5MB cho ảnh bài viết
        if (command.FileLength <= 0 || command.FileLength > 5 * 1024 * 1024)
            throw new ValidationException("File", "Dung lượng ảnh phải từ 1 byte đến tối đa 5 MB.");

        using var buffer = new MemoryStream();
        await command.FileStream.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        if (bytes.Length == 0 || bytes.Length > 5 * 1024 * 1024)
            throw new ValidationException("File", "Dung lượng ảnh phải từ 1 byte đến tối đa 5 MB.");

        var detectedMime = CommunityPostImageExtractor.DetectImageMimeType(bytes);
        if (detectedMime is null)
            throw new ValidationException("File", "Tệp tải lên không phải hình ảnh JPEG, PNG, WEBP hoặc GIF hợp lệ.");

        var fileExtension = detectedMime switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            _ => ".jpg"
        };
        var storageFileName = $"community/posts/{userId}/{Guid.NewGuid():N}{fileExtension}";

        using var uploadStream = new MemoryStream(bytes, writable: false);
        var imageUrl = await _fileStorage.UploadFileAsync(
            uploadStream,
            storageFileName,
            detectedMime,
            cancellationToken);

        return Result<string>.Success(imageUrl);
    }
}
