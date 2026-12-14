namespace CampusJob.Application.Features.Notifications.DTOs;

public sealed record NotificationOutboxClaimDto(
    long OutboxId,
    string ClaimToken,
    string RecipientUserId,
    int Attempt,
    DateTime ClaimedUntilUtc,
    RealtimeNotificationEvent Notification,
    bool RealtimeDelivered = false,
    bool EmailDelivered = false,
    string? RecipientEmail = null,
    string? RecipientName = null,
    string? EventType = null,
    bool PushDelivered = false,
    IReadOnlyList<long>? AcceptedDeviceIds = null);

public enum NotificationDispatchOutcome { Delivered, TransientFailure, TimedOut, PermanentFailure, EmailTransientFailure, PushTransientFailure, PushNotConfigured }
