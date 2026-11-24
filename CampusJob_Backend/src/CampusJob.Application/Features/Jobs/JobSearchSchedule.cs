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
        var oneDay = TimeSpan.FromDays(1);
        var shiftEnd = end < start ? end.Add(oneDay) : end;

        if (criteria.StartTime is { } lower && criteria.EndTime is { } upper)
        {
            if (upper <= lower)
            {
                // Khung lọc qua đêm (vd: 21:00 -> 07:00 = [21:00, 31:00])
                var queryEnd = upper.Add(oneDay);
                var fitsSameDay = start >= lower && shiftEnd <= queryEnd;
                var fitsNextMorning = start.Add(oneDay) >= lower && shiftEnd.Add(oneDay) <= queryEnd;
                return fitsSameDay || fitsNextMorning;
            }

            return start >= lower && shiftEnd <= upper;
        }

        if (criteria.StartTime is { } minStart && start < minStart)
            return false;

        // EndTime-only: dùng shiftEnd (đã +24h với ca qua đêm) để ca 22:00-06:00 không lọt bộ lọc "kết thúc trước 12:00"
        if (criteria.EndTime is { } maxEnd && shiftEnd > maxEnd)
            return false;

        return true;
    }
}
