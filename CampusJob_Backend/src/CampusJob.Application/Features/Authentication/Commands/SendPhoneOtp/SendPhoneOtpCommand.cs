namespace CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;

public record SendPhoneOtpCommand
{
    public string PhoneNumber { get; init; } = string.Empty;
}
