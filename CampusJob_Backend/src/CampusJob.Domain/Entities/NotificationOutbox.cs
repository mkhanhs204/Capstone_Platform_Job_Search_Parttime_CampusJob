using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to notification_outbox.</summary>
public class NotificationOutbox : BaseEntity<long>
{
    public string EventKey { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string RecipientUserId { get; set; } = string.Empty;
    public long? ApplicationId { get; set; }
    public long? NotificationId { get; set; }
    // Version 0 identifies legacy rows whose notification cannot be inferred safely.
    public int PayloadVersion { get; set; }
    public string? NotificationType { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public string Payload { get; set; } = string.Empty;
    public NotificationOutboxDeliveryStatus DeliveryStatus { get; set; } = NotificationOutboxDeliveryStatus.Pending;
    public int AttemptCount { get; set; } = 0;
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? RealtimeDeliveredAtUtc { get; set; }
    public DateTime? EmailDeliveredAtUtc { get; set; }
    public DateTime? PushDeliveredAtUtc { get; set; }
    public string? LastError { get; set; }
    public string? ClaimToken { get; set; }
    public DateTime? ClaimedUntilUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User RecipientUser { get; set; } = null!;
    public Application? Application { get; set; }
    public Notification? Notification { get; set; }
}
