namespace CampusJob.Application.Features.Notifications.DTOs;

public sealed record NotificationDto(
    long Id,
    string NotificationType,
    string Title,
    string Content,
    bool IsRead,
    DateTime CreatedAtUtc
);

public sealed record UnreadNotificationCountDto(int UnreadCount);
