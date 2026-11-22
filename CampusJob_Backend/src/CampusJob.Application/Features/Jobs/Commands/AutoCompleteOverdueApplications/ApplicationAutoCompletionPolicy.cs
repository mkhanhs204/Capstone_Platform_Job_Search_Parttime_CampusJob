using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

public static class ApplicationAutoCompletionPolicy
{
    public static readonly TimeSpan GracePeriod = TimeSpan.FromHours(72);

    public static bool IsEligible(ApplicationEntity application, DateTime nowUtc)
    {
        if (application.Status != ApplicationStatus.Confirmed || nowUtc < DateTime.MinValue.Add(GracePeriod))
            return false;

        var cutoffUtc = nowUtc.Subtract(GracePeriod);
        if (application.JobTimeSlot is { } shift)
            return IsValidShift(shift) && VietnamTimeHelper.GetShiftEndUtc(shift) <= cutoffUtc;

        if (application.JobRecurringShift is { } recurring)
            return VietnamTimeHelper.GetRecurringShiftWindowUtc(recurring) is { } window && window.EndUtc <= cutoffUtc;

        if (application.Job?.JobType == JobType.ProjectDeadline)
            return ApplicationWorkMapping.AsUtc(application.Job.Deadline) is { } deadlineUtc && deadlineUtc <= cutoffUtc;

        return false;
    }

    // Shared with job posting and offer validation, including next-day end times.
    public static bool IsValidShift(JobTimeSlot? shift) => shift is not null &&
        CampusJob.Domain.Rules.ShiftTimeRules.IsValidShift(shift.WorkDate, shift.StartTime, shift.EndTime);
}
