using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Rules;

/// <summary>Validates the identity of the resource an application targets.</summary>
public static class ApplicationTargetRules
{
    public static bool IsValid(JobType jobType, long jobId, long? jobTimeSlotId, long? jobRecurringShiftId)
    {
        if (jobId <= 0 || jobTimeSlotId is <= 0 || jobRecurringShiftId is <= 0)
            return false;

        return jobType switch
        {
            JobType.SpecificShift => jobTimeSlotId.HasValue && !jobRecurringShiftId.HasValue,
            JobType.RecurringParttime => !jobTimeSlotId.HasValue && jobRecurringShiftId.HasValue,
            JobType.ProjectDeadline => !jobTimeSlotId.HasValue && !jobRecurringShiftId.HasValue,
            _ => false
        };
    }
}
