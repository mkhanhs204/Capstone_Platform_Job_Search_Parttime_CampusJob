namespace CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;

public record VerifyPhoneOtpCommand
{
    public string PhoneNumber { get; init; } = string.Empty;
    public string OtpCode { get; init; } = string.Empty;
}
