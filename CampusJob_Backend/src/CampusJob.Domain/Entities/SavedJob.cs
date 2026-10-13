using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to saved_job.</summary>
public class SavedJob
{
    public string JobSeekerId { get; set; } = string.Empty;
    public long JobId { get; set; }
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;
    public JobSeeker JobSeeker { get; set; } = null!;
    public Job Job { get; set; } = null!;
}
