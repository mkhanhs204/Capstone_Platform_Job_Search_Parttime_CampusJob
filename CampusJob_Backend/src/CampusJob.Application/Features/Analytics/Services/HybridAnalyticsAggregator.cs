using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Services;

/// <summary>Combines durable daily snapshots with live counts for missing days and today.</summary>
public sealed class HybridAnalyticsAggregator(IAnalyticsRepository repository, IClock clock)
{
    public async Task<AnalyticsOverviewDto> GetOverviewAsync(DateOnly? from = null, DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var today = VietnamAnalyticsCalendar.GetDate(now);
        var end = to ?? today;
        var start = from ?? end.AddDays(-Math.Min(29, end.DayNumber));
        if (end > today)
            throw new AppException(ErrorCode.AnalyticsFutureDateInvalid);
        // The first representable local day starts before DateTime.MinValue in UTC.
        if (start == DateOnly.MinValue || start > end || end.DayNumber - start.DayNumber >= 366)
            throw new AppException(ErrorCode.AnalyticsDateRangeInvalid);

        var historicalEnd = end < today ? end.AddDays(1) : today;
        var snapshots = start < historicalEnd
            ? await repository.GetSnapshotsAsync(start, historicalEnd, cancellationToken)
            : [];
        var byDate = snapshots.ToDictionary(snapshot => snapshot.StatsDate);
        long jobs = 0, reports = 0;
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (date < today && byDate.TryGetValue(date, out var snapshot))
            {
                jobs += snapshot.JobsCreated;
                reports += snapshot.ReportsCreated;
                continue;
            }

            // Missing is different from zero. Keep reads free of snapshot writes.
            var counts = await repository.CalculateAsync(VietnamAnalyticsCalendar.StartUtc(date),
                date == today ? now : VietnamAnalyticsCalendar.StartUtc(date.AddDays(1)), cancellationToken);
            jobs += counts.JobsCreated;
            reports += counts.ReportsCreated;
        }

        return new(start, end, jobs, reports);
    }
}
