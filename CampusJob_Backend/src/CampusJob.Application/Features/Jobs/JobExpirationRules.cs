using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs;

public static class JobExpirationRules
{
    public static bool IsExpired(Job job, DateTime nowUtc) =>
        job.Status == JobStatus.Expired || job.ExpiredAtUtc <= nowUtc || (job.JobType switch
        {
            JobType.SpecificShift => job.JobTimeSlots.Count > 0 && job.JobTimeSlots.All(slot =>
                VietnamTimeHelper.GetShiftEndUtc(slot.WorkDate, slot.StartTime, slot.EndTime) <= nowUtc),
            JobType.RecurringParttime => job.RecurringShifts.Count > 0 && job.RecurringShifts.All(shift =>
                VietnamTimeHelper.GetRecurringShiftWindowUtc(shift) is { } window && window.EndUtc <= nowUtc),
            JobType.ProjectDeadline => job.Deadline <= nowUtc,
            _ => false,
        });
}
