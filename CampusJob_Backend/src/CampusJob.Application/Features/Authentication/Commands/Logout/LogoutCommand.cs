namespace CampusJob.Application.Features.Authentication.Commands.Logout;

public record LogoutCommand
{
    public string? UserId { get; init; }
    public string? SessionId { get; init; }
    public bool LogoutAllDevices { get; init; } = false;
}
