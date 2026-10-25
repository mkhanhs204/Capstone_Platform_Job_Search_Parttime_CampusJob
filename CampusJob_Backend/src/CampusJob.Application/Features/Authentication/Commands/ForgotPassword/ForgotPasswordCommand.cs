namespace CampusJob.Application.Features.Authentication.Commands.ForgotPassword;

public record ForgotPasswordCommand
{
    public string Email { get; init; } = string.Empty;
}
