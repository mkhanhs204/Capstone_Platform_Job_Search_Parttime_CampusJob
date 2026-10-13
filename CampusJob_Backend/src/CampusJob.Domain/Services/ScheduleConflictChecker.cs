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
        if (date1 != date2) return false;
        return range1.OverlapsWith(range2);
    }
}
