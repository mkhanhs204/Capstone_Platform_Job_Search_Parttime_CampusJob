using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to jobseeker_portfolio_idempotency; decoupled from jobseeker_portfolio_media so late retries never recreate deleted items.</summary>
public class JobSeekerPortfolioIdempotencyRecord : BaseEntity<long>
{
    public const int IdempotencyKeyMaxLength = 128;
    public const int RequestFingerprintLength = 64;

    public string JobSeekerId { get; set; } = string.Empty;
    public PortfolioCreationOperationType OperationType { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public long MediaId { get; set; }
    public PortfolioMediaType ResponseMediaType { get; set; }
    public string ResponseMediaUrl { get; set; } = string.Empty;
    public string? ResponseCaption { get; set; }
    public int ResponseDisplayOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public JobSeeker JobSeeker { get; set; } = null!;
}
