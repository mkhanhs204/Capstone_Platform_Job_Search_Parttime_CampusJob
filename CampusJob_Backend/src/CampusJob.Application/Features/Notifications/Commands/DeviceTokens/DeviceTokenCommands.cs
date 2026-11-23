using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Notifications.Commands.DeviceTokens;

public sealed record RegisterDeviceTokenCommand(string DeviceToken, string Platform = "android", string? DeviceId = null);

public sealed class RegisterDeviceTokenHandler(
    ICurrentUser currentUser,
    IUserDeviceTokenRepository repository,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    private static readonly HashSet<string> AllowedPlatforms = new(StringComparer.OrdinalIgnoreCase)
    {
        "android", "ios", "web"
    };

    public async Task<Result<bool>> HandleAsync(RegisterDeviceTokenCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var token = command.DeviceToken?.Trim();
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.DeviceToken)] = ["DeviceToken must be a non-empty string up to 512 characters."]
            });
        }

        var platform = string.IsNullOrWhiteSpace(command.Platform) ? "android" : command.Platform.Trim().ToLowerInvariant();
        if (!AllowedPlatforms.Contains(platform))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.Platform)] = ["Platform must be one of: android, ios, web."]
            });
        }

        await repository.UpsertAsync(userId, token, platform, command.DeviceId, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}

public sealed record UnregisterDeviceTokenCommand(string DeviceToken);

public sealed class UnregisterDeviceTokenHandler(
    ICurrentUser currentUser,
    IUserDeviceTokenRepository repository,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(UnregisterDeviceTokenCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var token = command.DeviceToken?.Trim();
        if (string.IsNullOrWhiteSpace(token))
            return Result<bool>.Success(true);

        await repository.DeactivateAsync(userId, token, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
