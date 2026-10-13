using CampusJob.Domain.Common;

namespace CampusJob.Domain.Entities;

public class PostingQuota : BaseEntity
{
    public Guid RecruiterId { get; set; }
    public Recruiter Recruiter { get; set; } = null!;

    public int TotalQuota { get; set; }
    public int UsedQuota { get; set; }
    public int RemainingQuota => TotalQuota - UsedQuota;
    public DateTime ExpiryDateUtc { get; set; }

    public bool HasAvailableQuota() => RemainingQuota > 0 && ExpiryDateUtc > DateTime.UtcNow;

    public void ConsumeQuota()
    {
        if (!HasAvailableQuota())
            throw new InvalidOperationException("No remaining quota or quota has expired.");
        UsedQuota++;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
