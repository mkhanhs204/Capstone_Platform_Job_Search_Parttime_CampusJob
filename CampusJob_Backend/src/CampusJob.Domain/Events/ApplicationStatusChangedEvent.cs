using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Events;

public record ApplicationStatusChangedEvent(
    long ApplicationId,
    string JobSeekerId,
    ApplicationStatus PreviousStatus,
    ApplicationStatus NewStatus,
    DateTime OccurredOnUtc
) : IDomainEvent;
