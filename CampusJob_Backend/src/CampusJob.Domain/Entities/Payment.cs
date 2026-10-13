using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Entities;

public class Payment : BaseEntity
{
    public Guid RecruiterId { get; set; }
    public Recruiter Recruiter { get; set; } = null!;

    public Money Amount { get; set; } = null!;
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;
    public string TransactionCode { get; set; } = string.Empty;
    public string? PaymentGatewayReference { get; set; }
    public string? Description { get; set; }

    public void MarkSuccess(string gatewayReference)
    {
        Status = PaymentStatus.Success;
        PaymentGatewayReference = gatewayReference;
        UpdatedAtUtc = DateTime.UtcNow;

        AddDomainEvent(new PaymentVerifiedEvent(Id, RecruiterId, Amount.Amount, TransactionCode, DateTime.UtcNow));
    }

    public void MarkFailed()
    {
        Status = PaymentStatus.Failed;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
