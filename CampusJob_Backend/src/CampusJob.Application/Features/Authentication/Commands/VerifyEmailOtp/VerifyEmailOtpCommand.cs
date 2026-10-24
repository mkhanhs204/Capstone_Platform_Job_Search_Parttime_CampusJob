namespace CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;

public record VerifyEmailOtpCommand
{
    public string Email { get; init; } = string.Empty;
    public string OtpCode { get; init; } = string.Empty;
}
