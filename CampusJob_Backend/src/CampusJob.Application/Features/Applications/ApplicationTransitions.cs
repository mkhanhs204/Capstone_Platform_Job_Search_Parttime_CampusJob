using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Applications;

public static class ApplicationTransitions
{
    // Authentication, ownership, deadlines and capacity remain the handler's responsibility.
    public static void Apply(ApplicationEntity application, ApplicationStatus next, DateTime occurredAtUtc,
        ApplicationTransitionFlow flow = ApplicationTransitionFlow.Recruitment)
    {
        if (!ApplicationTransitionRules.CanTransition(application.Status, next, flow))
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);
        application.ChangeStatus(next, occurredAtUtc, flow);
    }
}
