namespace CampusJob.Application.Features.Notifications.DTOs;

/// <summary>A persisted notification's stable realtime identity and display data.</summary>
public sealed record RealtimeNotificationEvent(
    string EventId,
    long Id,
    string NotificationType,
    string Title,
    string Message,
    DateTime Timestamp,
    object? Payload = null);
