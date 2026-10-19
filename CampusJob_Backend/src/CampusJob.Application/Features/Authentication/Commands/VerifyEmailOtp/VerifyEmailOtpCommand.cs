namespace CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp
{
    public class VerifyEmailOtpCommand
    {
        public string Email { get; set; } = string.Empty;
        public string OtpCode { get; set; } = string.Empty;
    }
}
