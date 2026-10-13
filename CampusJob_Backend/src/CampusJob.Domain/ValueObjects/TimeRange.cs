namespace CampusJob.Domain.ValueObjects;

public record TimeRange(TimeSpan StartTime, TimeSpan EndTime)
{
    public bool OverlapsWith(TimeRange other)
    {
        return StartTime < other.EndTime && EndTime > other.StartTime;
    }

    public bool IsNightShift()
    {
        // Considered night shift if starting after 22:00 or ending before 06:00
        return StartTime >= TimeSpan.FromHours(22) || EndTime <= TimeSpan.FromHours(6);
    }
}
