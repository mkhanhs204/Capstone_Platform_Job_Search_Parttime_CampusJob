using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Jobs;

public static class JobSearchSchedule
{
    public static bool Matches(Job job, JobSearchCriteriaDto criteria, DateTime? nowUtc = null) =>
        !HasScheduleFilter(criteria) || NextAvailableOccurrence(job, criteria, nowUtc ?? DateTime.UtcNow).HasValue;

    public static bool HasScheduleFilter(JobSearchCriteriaDto criteria) =>
        criteria.WorkDate.HasValue || criteria.StartTime.HasValue || criteria.EndTime.HasValue;

    public static (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime)? NextAvailableOccurrence(
        Job job, JobSearchCriteriaDto criteria, DateTime nowUtc)
    {
        var next = AvailableOccurrences(job, criteria, nowUtc).OrderBy(s => s.WorkDate).ThenBy(s => s.StartTime).ToArray();
        return next.Length == 0 ? null : next[0];
    }

    private static IEnumerable<(DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime)> AvailableOccurrences(
        Job job, JobSearchCriteriaDto criteria, DateTime nowUtc)
    {
        if (job.JobType == JobType.SpecificShift)
        {
            foreach (var slot in job.JobTimeSlots)
            {
                if (criteria.WorkDate.HasValue && slot.WorkDate != criteria.WorkDate || !HoursMatch(slot.StartTime, slot.EndTime, criteria)) continue;
                var target = new JobApplication { Job=job,JobId=job.Id,JobTimeSlot=slot,JobTimeSlotId=slot.Id };
                if (JobAvailability.Remaining(target, nowUtc) > 0) yield return (slot.WorkDate,slot.StartTime,slot.EndTime);
            }
        }
        else if (job.JobType == JobType.RecurringParttime)
        {
            foreach (var group in job.RecurringShifts)
            {
                if (criteria.WorkDate.HasValue && (criteria.WorkDate < group.StartDate || criteria.WorkDate > group.EndDate) ||
                    !HoursMatch(group.StartTime,group.EndTime,criteria)) continue;
                var dates = VietnamTimeHelper.GetRecurringWorkDates(criteria.WorkDate ?? group.StartDate,criteria.WorkDate ?? group.EndDate,group.DaysOfWeek);
                if (!dates.HasValue) continue;
                var target = new JobApplication { Job=job,JobId=job.Id,JobRecurringShift=group,JobRecurringShiftId=group.Id };
                if (JobAvailability.Remaining(target,nowUtc) > 0) yield return (dates.Value.First,group.StartTime,group.EndTime);
            }
        }
        // Projects have no scheduled occurrence; date/hour filters do not match them.
    }

    private static bool HoursMatch(TimeSpan start, TimeSpan end, JobSearchCriteriaDto criteria)
    {
        if (criteria.StartTime is { } lower && criteria.EndTime is { } upper)
        {
            var queryEnd = upper <= lower ? upper.Add(TimeSpan.FromDays(1)) : upper;
            var shiftEnd = end < start ? end.Add(TimeSpan.FromDays(1)) : end;
            return start >= lower && shiftEnd <= queryEnd;
        }
        return (!criteria.StartTime.HasValue || start >= criteria.StartTime) &&
            (!criteria.EndTime.HasValue || end <= criteria.EndTime);
    }
}
