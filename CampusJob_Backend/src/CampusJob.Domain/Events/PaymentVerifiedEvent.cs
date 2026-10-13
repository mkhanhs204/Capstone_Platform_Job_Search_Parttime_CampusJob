using CampusJob.Domain.Common;

namespace CampusJob.Domain.Events;

public record PaymentVerifiedEvent(
    Guid PaymentId,
    Guid RecruiterId,
    decimal Amount,
    string TransactionCode,
    DateTime OccurredOnUtc
) : IDomainEvent;
