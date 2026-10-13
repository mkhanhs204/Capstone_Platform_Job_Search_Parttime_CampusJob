using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to backup_records.</summary>
public class BackupRecord : BaseEntity<long>
{
    public string BackupName { get; set; } = string.Empty;
    public BackupRecordStatus Status { get; set; } = BackupRecordStatus.Creating;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<RestoreHistory> RestoreHistorys { get; set; } = new List<RestoreHistory>();
}
