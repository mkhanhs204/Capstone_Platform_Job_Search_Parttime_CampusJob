using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to system_logs.</summary>
public class SystemLog : BaseEntity<long>
{
    public string? ActorUserId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
