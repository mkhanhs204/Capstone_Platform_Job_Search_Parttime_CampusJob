using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to restore_history.</summary>
public class RestoreHistory : BaseEntity<long>
{
    public long BackupId { get; set; }
    public RestoreHistoryStatus Status { get; set; } = RestoreHistoryStatus.Queued;
    public string? RequestedByUserId { get; set; }
    public string? Reason { get; set; }
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? TargetDatabase { get; set; }
    public string? ErrorMessage { get; set; }
    public BackupRecord Backup { get; set; } = null!;
}
