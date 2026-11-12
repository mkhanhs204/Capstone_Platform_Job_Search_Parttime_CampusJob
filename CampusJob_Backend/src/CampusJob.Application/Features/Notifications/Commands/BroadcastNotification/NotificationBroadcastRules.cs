using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;

public static class NotificationBroadcastRules
{
    public static string NormalizeTargetRole(string? targetRole)
    {
        var role = string.IsNullOrWhiteSpace(targetRole) ? "ALL" : targetRole.Trim().ToUpperInvariant();
        if (role is not ("ALL" or "JOBSEEKER" or "RECRUITER" or "MANAGER"))
            throw new AppException(ErrorCode.NotificationTargetRoleInvalid);
        return role;
    }

    public static void Validate(BroadcastNotificationCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Trim().Length is < 3 or > 255)
            throw new AppException(ErrorCode.NotificationTitleInvalid);
        if (string.IsNullOrWhiteSpace(command.Content) || command.Content.Trim().Length is < 5 or > 5000)
            throw new AppException(ErrorCode.NotificationContentInvalid);
        if (command.NotificationType?.Trim().ToUpperInvariant().Length > 50)
            throw new AppException(ErrorCode.NotificationTypeInvalid);
        NormalizeTargetRole(command.TargetRole);
    }
}
