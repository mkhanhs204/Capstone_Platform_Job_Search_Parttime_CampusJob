namespace CampusJob.Application.Features.Notifications.DTOs;

public sealed record NotificationOutboxClaimDto(
    long OutboxId,
    string ClaimToken,
    string RecipientUserId,
    int Attempt,
    DateTime ClaimedUntilUtc,
    RealtimeNotificationEvent Notification);

public enum NotificationDispatchOutcome { Delivered, TransientFailure, TimedOut, PermanentFailure }
