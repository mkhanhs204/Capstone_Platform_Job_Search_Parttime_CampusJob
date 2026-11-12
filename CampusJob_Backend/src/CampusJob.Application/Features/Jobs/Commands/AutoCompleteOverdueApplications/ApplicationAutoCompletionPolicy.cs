using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

public static class ApplicationAutoCompletionPolicy
{
    public static readonly TimeSpan GracePeriod = TimeSpan.FromHours(72);

    public static bool IsEligible(ApplicationEntity application, DateTime nowUtc)
    {
        var shift = application.JobTimeSlot;
        return application.Status == ApplicationStatus.Confirmed && IsValidShift(shift) &&
            nowUtc >= DateTime.MinValue.Add(GracePeriod) &&
            VietnamTimeHelper.GetShiftEndUtc(shift) <= nowUtc.Subtract(GracePeriod);
    }

    // Shared with job posting and offer validation, including next-day end times.
    public static bool IsValidShift(JobTimeSlot? shift) => shift is not null &&
        CampusJob.Domain.Rules.ShiftTimeRules.IsValidShift(shift.WorkDate, shift.StartTime, shift.EndTime);
}
