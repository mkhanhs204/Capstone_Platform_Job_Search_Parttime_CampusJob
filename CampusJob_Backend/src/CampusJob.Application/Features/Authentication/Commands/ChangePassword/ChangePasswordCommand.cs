namespace CampusJob.Application.Features.Authentication.Commands.ChangePassword;

public record ChangePasswordCommand
{
    public string CurrentPassword { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
    public string ConfirmNewPassword { get; init; } = string.Empty;
    public bool StaySignedIn { get; init; } = true;
}
