namespace CampusJob.Application.Features.Authentication.Commands.Login;

public record LoginCommand
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string ClientType { get; init; } = "WEB";
}
