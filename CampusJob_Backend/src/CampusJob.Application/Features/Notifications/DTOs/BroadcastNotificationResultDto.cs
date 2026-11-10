namespace CampusJob.Application.Features.Notifications.DTOs;

public sealed record BroadcastNotificationResultDto(
    bool Success,
    int TotalSent,
    string Title,
    string NotificationType,
    string TargetRole,
    DateTime CreatedAtUtc);
