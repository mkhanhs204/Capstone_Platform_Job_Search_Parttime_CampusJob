using ApplicationEntity = CampusJob.Domain.Entities.Application;
using CampusJob.Domain.Enums;

namespace CampusJob.Tests.Shared;

internal static class ApplicationTestStates
{
    // Seed business fixtures via the ordinary recruitment lifecycle, never via an unchecked setter.
    public static void MoveToTestStatus(this ApplicationEntity application, ApplicationStatus target)
    {
        if (application.Status == target) return;
        var now = DateTime.UtcNow;
        if (application.Status == ApplicationStatus.Pending && target is not ApplicationStatus.Offered and
            not ApplicationStatus.Rejected and not ApplicationStatus.Withdrawn)
            application.ChangeStatus(ApplicationStatus.Offered, now, ApplicationTransitionFlow.Recruitment);
        if (application.Status == ApplicationStatus.Offered && target is ApplicationStatus.Completed or ApplicationStatus.NoShow)
            application.ChangeStatus(ApplicationStatus.Confirmed, now, ApplicationTransitionFlow.Recruitment);
        application.ChangeStatus(target, now, ApplicationTransitionFlow.Recruitment);
        application.ClearDomainEvents();
    }
}
