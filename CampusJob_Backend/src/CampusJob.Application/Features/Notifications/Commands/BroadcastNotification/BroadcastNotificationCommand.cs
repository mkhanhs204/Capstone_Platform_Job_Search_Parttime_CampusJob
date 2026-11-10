namespace CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;

public sealed record BroadcastNotificationCommand(
    string? Title,
    string? Content,
    string? NotificationType = "SYSTEM",
    string? TargetRole = "ALL");
