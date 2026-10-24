namespace CampusJob.Application.Features.Authentication.Commands.ResetPassword;

public record ResetPasswordCommand
{
    public string Email { get; init; } = string.Empty;
    public string OtpCode { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
    public string ConfirmNewPassword { get; init; } = string.Empty;
}
