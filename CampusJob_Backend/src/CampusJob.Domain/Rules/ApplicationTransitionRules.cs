using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Rules;

public static class ApplicationTransitionRules
{
    // Existing recruiter/attendance callers use ChangeStatus without a flow. Preserve their
    // supported transitions while still rejecting arbitrary jumps and reopening final states.
    public static bool CanTransition(ApplicationStatus current, ApplicationStatus next) =>
        Enum.GetValues<ApplicationTransitionFlow>().Any(flow => CanTransition(current, next, flow));

    public static bool CanTransition(ApplicationStatus current, ApplicationStatus next, ApplicationTransitionFlow flow)
    {
        if (!Enum.IsDefined(current) || !Enum.IsDefined(next) || !Enum.IsDefined(flow)) return false;
        if (current == next) return true; // Idempotent entity operation: no event or timestamp change.

        return flow switch
        {
            ApplicationTransitionFlow.Recruitment => (current, next) switch
            {
                (ApplicationStatus.Pending, ApplicationStatus.Offered or ApplicationStatus.Rejected or ApplicationStatus.Withdrawn) => true,
                (ApplicationStatus.Offered, ApplicationStatus.Confirmed or ApplicationStatus.Declined or ApplicationStatus.OfferExpired or ApplicationStatus.CancelledConflict) => true,
                (ApplicationStatus.Confirmed, ApplicationStatus.Completed or ApplicationStatus.NoShow) => true,
                _ => false
            },
            ApplicationTransitionFlow.DirectAssignment => current == ApplicationStatus.Pending && next == ApplicationStatus.Confirmed,
            ApplicationTransitionFlow.Attendance => current == ApplicationStatus.Confirmed &&
                next is ApplicationStatus.Completed or ApplicationStatus.NoShow or ApplicationStatus.Withdrawn,
            // The worker owns the 72-hour/shift-time checks; this is only its state prerequisite.
            ApplicationTransitionFlow.AutomaticCompletion => current == ApplicationStatus.Confirmed && next == ApplicationStatus.Completed,
            _ => false
        };
    }

    public static bool IsTerminal(ApplicationStatus status) => status is ApplicationStatus.Declined or
        ApplicationStatus.OfferExpired or ApplicationStatus.CancelledConflict or ApplicationStatus.Rejected or
        ApplicationStatus.Withdrawn or ApplicationStatus.Completed or ApplicationStatus.NoShow;
}
