namespace CampusJob.Application.Features.Analytics;

public static class VietnamAnalyticsCalendar
{
    // Vietnam uses UTC+7 without daylight saving time.
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateOnly GetDate(DateTime utc) => DateOnly.FromDateTime(utc.Add(Offset));

    public static DateTime StartUtc(DateOnly date) =>
        date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).Subtract(Offset);
}
