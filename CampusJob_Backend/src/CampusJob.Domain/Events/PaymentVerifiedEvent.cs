using CampusJob.Domain.Common;

namespace CampusJob.Domain.Events;

public record PaymentVerifiedEvent(
    long PaymentId,
    string RecruiterId,
    decimal Amount,
    string TransactionCode,
    DateTime OccurredOnUtc
) : IDomainEvent;
