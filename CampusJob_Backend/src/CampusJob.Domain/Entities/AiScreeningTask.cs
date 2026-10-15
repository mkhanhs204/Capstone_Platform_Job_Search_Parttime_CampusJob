using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to ai_screening_tasks.</summary>
public class AiScreeningTask : BaseEntity<long>
{
    public long ApplicationId { get; set; }
    public AiScreeningTaskStatus Status { get; set; } = AiScreeningTaskStatus.Pending;
    public int RetryCount { get; set; } = 0;
    public DateTime? NextRetryAtUtc { get; set; }
    public string? WorkerId { get; set; }
    public DateTime? LockedUntil { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public Application Application { get; set; } = null!;
}
