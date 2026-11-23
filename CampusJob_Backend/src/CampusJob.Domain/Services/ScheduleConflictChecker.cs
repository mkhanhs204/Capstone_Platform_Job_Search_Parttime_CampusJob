using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Services;

public class ScheduleConflictChecker
{
    public bool HasConflict(
        DateOnly date1,
        TimeRange range1,
        DateOnly date2,
        TimeRange range2)
    {
        var (start1, end1) = ToDateTimeInterval(date1, range1);
        var (start2, end2) = ToDateTimeInterval(date2, range2);
        return start1 < end2 && start2 < end1;
    }

    private static (DateTime Start, DateTime End) ToDateTimeInterval(DateOnly date, TimeRange range)
    {
        var start = date.ToDateTime(TimeOnly.MinValue).Add(range.StartTime);
        var endDate = range.EndTime < range.StartTime ? date.AddDays(1) : date;
        var end = endDate.ToDateTime(TimeOnly.MinValue).Add(range.EndTime);
        return (start, end);
    }
}
