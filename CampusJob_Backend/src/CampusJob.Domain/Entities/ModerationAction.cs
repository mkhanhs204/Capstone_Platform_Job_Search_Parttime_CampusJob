using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to moderation_actions.</summary>
public class ModerationAction : BaseEntity<long>
{
    public string ModeratorId { get; set; } = string.Empty;
    public long? ReportId { get; set; }
    public ModerationActionContentType ContentType { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public ModerationActionAction Action { get; set; }
    public string? Reason { get; set; }
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User Moderator { get; set; } = null!;
}
