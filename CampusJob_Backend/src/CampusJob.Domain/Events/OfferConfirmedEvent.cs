using CampusJob.Domain.Common;

namespace CampusJob.Domain.Events;

public record OfferConfirmedEvent(
    long OfferId,
    long ApplicationId,
    string RecruiterId,
    string JobSeekerId,
    DateTime OccurredOnUtc
) : IDomainEvent;
