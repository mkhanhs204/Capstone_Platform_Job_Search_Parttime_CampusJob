using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to payment_events.</summary>
public class PaymentEvent : BaseEntity<long>
{
    public long PurchaseId { get; set; }
    public string ProviderEventId { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public bool Processed { get; set; } = false;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public RecruiterPackagePurchase Purchase { get; set; } = null!;
}
