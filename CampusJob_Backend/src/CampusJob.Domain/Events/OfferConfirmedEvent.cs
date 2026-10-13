using CampusJob.Domain.Common;

namespace CampusJob.Domain.Events;

public record OfferConfirmedEvent(
    Guid OfferId,
    Guid ApplicationId,
    Guid RecruiterId,
    Guid JobSeekerId,
    DateTime OccurredOnUtc
) : IDomainEvent;
