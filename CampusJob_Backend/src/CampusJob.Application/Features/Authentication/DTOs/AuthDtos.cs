namespace CampusJob.Application.Features.Authentication.DTOs
{
    public record RegisterResultDto(
    string UserId,
    string Email,
    string AccountStatus,
    string Message
    );
    public record UserAuthDto(
    string Id,
    string Username,
    string Email,
    string? FullName,
    string Role,
    string AccountStatus,
    string? AvatarUrl
    );

    public record AuthTokensResultDto(
        string AccessToken,
        string RefreshToken,
        int ExpiresInSeconds,
        DateTime RefreshTokenExpiresAtUtc,
        UserAuthDto User
    );
}

