namespace CampusJob.Application.Features.Authentication.Commands.ResendOtp;

public record ResendOtpCommand
{
    public string Email { get; init; } = string.Empty;
    public string OtpChannel { get; init; } = "EMAIL";
}
