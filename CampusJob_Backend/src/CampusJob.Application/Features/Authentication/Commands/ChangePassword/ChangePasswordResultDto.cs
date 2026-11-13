namespace CampusJob.Application.Features.Authentication.Commands.ChangePassword;

public record ChangePasswordResultDto(
    string Message,
    bool StayedSignedIn,
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? RefreshTokenExpiresAtUtc = null,
    int? ExpiresInSeconds = null);
