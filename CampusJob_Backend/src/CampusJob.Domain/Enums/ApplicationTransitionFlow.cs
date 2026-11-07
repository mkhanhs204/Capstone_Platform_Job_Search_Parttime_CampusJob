namespace CampusJob.Domain.Enums;

// Selected by server-side workflows, never by an application API request.
public enum ApplicationTransitionFlow
{
    Recruitment,
    DirectAssignment,
    Attendance,
    AutomaticCompletion
}
