using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to recruiter_quota_ledger.</summary>
public class RecruiterQuotaLedger : BaseEntity<long>
{
    public string RecruiterId { get; set; } = string.Empty;
    public long? PurchaseId { get; set; }
    public long? JobId { get; set; }
    public RecruiterQuotaLedgerQuotaType QuotaType { get; set; }
    public int QuantityChange { get; set; }
    public RecruiterQuotaLedgerReason Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Recruiter Recruiter { get; set; } = null!;
    public RecruiterPackagePurchase? Purchase { get; set; }
}
