using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Events;

public record ApplicationStatusChangedEvent(
    Guid ApplicationId,
    Guid JobSeekerId,
    ApplicationStatus PreviousStatus,
    ApplicationStatus NewStatus,
    DateTime OccurredOnUtc
) : IDomainEvent;
