using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_cv.</summary>
public class JobSeekerCv : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public string? OriginalFileName { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public JobSeeker JobSeeker { get; set; } = null!;
}
