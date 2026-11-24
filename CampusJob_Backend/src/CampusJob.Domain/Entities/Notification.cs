using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to notification.</summary>
public class Notification : BaseEntity<long>
{
    public string UserId { get; set; } = string.Empty;
    // Survives SENT outbox retention so replay does not recreate an inbox item.
    public string? SourceEventKey { get; set; }
    public string? SourceEventType { get; set; }
    public long? SourceApplicationId { get; set; }
    public string NotificationType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? Payload { get; set; }
    public bool IsRead { get; set; } = false;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;

    public void MarkAsRead() => IsRead = true;
}
