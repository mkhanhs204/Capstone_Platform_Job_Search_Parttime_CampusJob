using CampusJob.Domain.Common;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to high_match_alert_deliveries to guarantee per-job idempotency across scans and digests.</summary>
public class HighMatchAlertDelivery : BaseEntity<long>
{
    public string JobSeekerId { get; set; } = string.Empty;
    public long JobId { get; set; }
    public decimal MatchScore { get; set; }
    public long? NotificationId { get; set; }
    public DateTime AlertedAtUtc { get; set; } = DateTime.UtcNow;
    public JobSeeker JobSeeker { get; set; } = null!;
    public Job Job { get; set; } = null!;
    public Notification? Notification { get; set; }
}
