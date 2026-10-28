using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to backup_records.</summary>
public class BackupRecord : BaseEntity<long>
{
    public string BackupName { get; set; } = string.Empty;
    public BackupRecordStatus Status { get; set; } = BackupRecordStatus.Creating;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? RequestedByUserId { get; set; }
    public string? Reason { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? StorageKey { get; set; }
    public long? SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ExecutionToken { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public int AttemptCount { get; set; }
    public ICollection<RestoreHistory> RestoreHistorys { get; set; } = new List<RestoreHistory>();
}
