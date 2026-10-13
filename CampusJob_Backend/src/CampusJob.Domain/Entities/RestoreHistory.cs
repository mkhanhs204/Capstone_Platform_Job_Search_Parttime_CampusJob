using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to restore_history.</summary>
public class RestoreHistory : BaseEntity<long>
{
    public long BackupId { get; set; }
    public RestoreHistoryStatus Status { get; set; } = RestoreHistoryStatus.Running;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public BackupRecord Backup { get; set; } = null!;
}
