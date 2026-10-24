namespace CampusJob.Application.Features.Authentication.Commands.RefreshToken;

public record RefreshTokenCommand
{
    public string RefreshToken { get; init; } = string.Empty;
}
