using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Account.Commands.UploadAvatar;

public class UploadAvatarHandler
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private readonly IUserRepository _userRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UploadAvatarHandler(
        IUserRepository userRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        UploadAvatarCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validate MIME type
        if (!AllowedMimeTypes.Contains(command.ContentType))
            throw new ValidationException("File", "Only JPEG, PNG, and WEBP image formats are supported for avatar.");

        // 2. Validate Dung lượng (Tối đa 2MB = 2 * 1024 * 1024 bytes)
        if (command.FileLength > 2 * 1024 * 1024)
            throw new ValidationException("File", "Avatar image size must not exceed 2 MB.");

        // 3. Storage file name
        var fileExtension = Path.GetExtension(command.FileName);
        var storageFileName = $"users/{userId}/avatar/{Guid.NewGuid():N}{fileExtension}";

        // 4. Upload lên Cloudinary
        var avatarUrl = await _fileStorage.UploadFileAsync(
            command.FileStream,
            storageFileName,
            command.ContentType,
            cancellationToken);

        // 5. Lưu URL vào CSDL
        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        user.AvatarUrl = avatarUrl;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success(avatarUrl);
    }
}
