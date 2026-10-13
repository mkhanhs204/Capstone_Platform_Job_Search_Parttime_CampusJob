using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to recruiter_package_purchase.</summary>
public class RecruiterPackagePurchase : BaseEntity<long>
{
    public string RecruiterId { get; set; } = string.Empty;
    public long PackageId { get; set; }
    public long OrderCode { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public decimal PricePaid { get; set; }
    public DateTime PurchasedAtUtc { get; set; } = DateTime.UtcNow;
    public Recruiter Recruiter { get; set; } = null!;
    public Package Package { get; set; } = null!;
    public ICollection<PaymentEvent> PaymentEvents { get; set; } = new List<PaymentEvent>();
    public ICollection<RecruiterQuotaLedger> RecruiterQuotaLedgers { get; set; } = new List<RecruiterQuotaLedger>();
}
