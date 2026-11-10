using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Features.Account.Commands.UploadAvatar;

public class UploadAvatarHandler(IUserRepository userRepository, IFileStorage fileStorage,
    IUnitOfWork unitOfWork, ICurrentUser currentUser, ILogger<UploadAvatarHandler>? logger = null)
{
    private readonly ILogger<UploadAvatarHandler> _logger = logger ?? NullLogger<UploadAvatarHandler>.Instance;

    public async Task<Result<string>> HandleAsync(UploadAvatarCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        var contentType = command.ContentType?.ToLowerInvariant() ?? string.Empty;
        var extension = contentType switch
        {
            "image/jpeg" => ".jpg", "image/png" => ".png", "image/webp" => ".webp", _ => null
        };
        if (extension is null)
            throw new ValidationException("File", "Only JPEG, PNG, and WEBP image formats are supported for avatar.");
        if (command.FileLength > 2 * 1024 * 1024)
            throw new ValidationException("File", "Avatar image size must not exceed 2 MB.");
        if (command.FileStream is null || !command.FileStream.CanRead || command.FileLength <= 0)
            throw new ValidationException("File", "A non-empty readable avatar image is required.");
        if (await userRepository.GetByIdWithRoleAsync(userId, cancellationToken) is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        // Upload outside the row-lock transaction. Each replacement has an immutable resource ID.
        var avatarUrl = await fileStorage.UploadFileAsync(command.FileStream,
            $"users/{userId}/avatar/{Guid.NewGuid():N}{extension}", contentType, cancellationToken);
        string? previousUrl = null;
        var commitAttempted = false;
        try
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);
            var user = await userRepository.GetForAvatarUpdateAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.AuthenticationRequired);
            previousUrl = user.AvatarUrl;
            user.AvatarUrl = avatarUrl;
            user.UpdatedAtUtc = DateTime.UtcNow;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            commitAttempted = true;
            await unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            // Never delete a resource if commit or rollback may have left it referenced by DB.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var rolledBack = false;
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); rolledBack = true; }
            catch { _logger.LogWarning("Avatar rollback could not be confirmed; uploaded media retained for review."); }
            if (rolledBack && !commitAttempted) await TryCleanupAsync(avatarUrl);
            else _logger.LogWarning("Avatar commit outcome is uncertain; uploaded media retained for review.");
            throw;
        }
        if (previousUrl != avatarUrl && IsOwnedAvatar(previousUrl, userId))
            await TryCleanupAsync(previousUrl!);
        return Result<string>.Success(avatarUrl);
    }

    private async Task TryCleanupAsync(string url)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try { await fileStorage.DeleteFileAsync(url, timeout.Token); }
        catch { _logger.LogWarning("Avatar media cleanup failed; storage cleanup requires retry/review."); }
    }

    private static bool IsOwnedAvatar(string? url, string ownerId) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host == "res.cloudinary.com" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
        && Regex.IsMatch(uri.AbsolutePath, @"\A/[^/]+/image/upload/(?:v\d+/)?users/" + Regex.Escape(ownerId)
            + @"/avatar/[a-f0-9]{32}\.(?:jpg|jpeg|png|webp)\z", RegexOptions.CultureInvariant);
}
