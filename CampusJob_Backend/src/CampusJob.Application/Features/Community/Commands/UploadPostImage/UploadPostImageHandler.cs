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
        if (command.FileLength > 5 * 1024 * 1024)
            throw new ValidationException("File", "Dung lượng ảnh tối đa là 5 MB.");

        var fileExtension = Path.GetExtension(command.FileName);
        if (string.IsNullOrWhiteSpace(fileExtension)) fileExtension = ".jpg";
        var storageFileName = $"community/posts/{userId}/{Guid.NewGuid():N}{fileExtension}";

        var imageUrl = await _fileStorage.UploadFileAsync(
            command.FileStream,
            storageFileName,
            command.ContentType,
            cancellationToken);

        return Result<string>.Success(imageUrl);
    }
}
