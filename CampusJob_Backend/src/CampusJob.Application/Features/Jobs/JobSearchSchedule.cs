using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Jobs;

public static class JobSearchSchedule
{
    // A date selects an actual occurrence start date. Time bounds contain the full shift.
    public static bool Matches(Job job, JobSearchCriteriaDto criteria)
    {
        if (!criteria.WorkDate.HasValue && !criteria.StartTime.HasValue && !criteria.EndTime.HasValue) return true;
        bool Hours(TimeSpan start, TimeSpan end)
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
        return job.JobType switch
        {
            JobType.SpecificShift => job.JobTimeSlots.Any(s => (!criteria.WorkDate.HasValue || s.WorkDate == criteria.WorkDate) && Hours(s.StartTime, s.EndTime)),
            JobType.RecurringParttime => job.RecurringShifts.Any(s =>
                VietnamTimeHelper.GetRecurringWorkDates(criteria.WorkDate ?? s.StartDate, criteria.WorkDate ?? s.EndDate, s.DaysOfWeek) is not null &&
                (!criteria.WorkDate.HasValue || criteria.WorkDate >= s.StartDate && criteria.WorkDate <= s.EndDate) && Hours(s.StartTime, s.EndTime)),
            _ => false // A project has no fixed work date or hours to match.
        };
    }
}
