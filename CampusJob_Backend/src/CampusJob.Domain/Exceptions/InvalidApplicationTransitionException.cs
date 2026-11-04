using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Exceptions;

public sealed class InvalidApplicationTransitionException(
    ApplicationStatus previousStatus, ApplicationStatus requestedStatus, ApplicationTransitionFlow? flow = null)
    : DomainException($"The application cannot transition from {previousStatus} to {requestedStatus}.")
{
    public ApplicationStatus PreviousStatus { get; } = previousStatus;
    public ApplicationStatus RequestedStatus { get; } = requestedStatus;
    public ApplicationTransitionFlow? Flow { get; } = flow;
}
