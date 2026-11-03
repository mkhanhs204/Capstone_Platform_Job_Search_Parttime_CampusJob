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

    // The current shift contract is same-day work in Vietnam (UTC+7).
    public static bool IsValidShift(JobTimeSlot? shift) => shift is not null &&
        shift.WorkDate != DateOnly.MinValue && shift.StartTime >= TimeSpan.Zero &&
        shift.EndTime < TimeSpan.FromDays(1) && shift.StartTime < shift.EndTime;
}
