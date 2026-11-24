using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to report.</summary>
public class Report : BaseEntity<long>
{
    public string ReporterId { get; set; } = string.Empty;
    public ReportTargetType TargetType { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? EvidenceImagesJson { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public User Reporter { get; set; } = null!;
}
