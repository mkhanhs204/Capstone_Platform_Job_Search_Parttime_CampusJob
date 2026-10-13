using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to application_status_history.</summary>
public class ApplicationStatusHistory : BaseEntity<long>
{
    public long ApplicationId { get; set; }
    public string? ActorUserId { get; set; }
    public string? OldStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string? ReasonCode { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Application Application { get; set; } = null!;
    public User? ActorUser { get; set; }
}
