namespace CampusJob.Domain.Entities;

/// <summary>Platform-wide creation counts for a complete calendar day in Vietnam (UTC+7).</summary>
public sealed class DailyAnalyticsSnapshot
{
    public DateOnly StatsDate { get; set; }
    public long JobsCreated { get; set; }
    public long ReportsCreated { get; set; }
    public DateTime CalculatedAtUtc { get; set; }
}
