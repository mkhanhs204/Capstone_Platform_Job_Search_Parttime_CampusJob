using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to review.</summary>
public class Review : BaseEntity<long>
{
    public long ApplicationId { get; set; }
    public string RecruiterId { get; set; } = string.Empty;
    public string JobSeekerId { get; set; } = string.Empty;
    public sbyte Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsHidden { get; set; } = false;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Application Application { get; set; } = null!;
}
