using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Services;

/// <summary>Cache complete UTC days; always query today's activity directly.</summary>
public sealed class AnalyticsAggregator(IAnalyticsRepository repository, ICacheService cache, IClock clock)
    : IAnalyticsAggregator
{
    private static string Key(DateOnly date) => $"analytics:daily:v1:{date:yyyyMMdd}";

    public async Task<IReadOnlyList<DailyActivityDto>> GetActivityAsync(AnalyticsPeriod period,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var dates = Enumerable.Range(0, period.ToDate.DayNumber - period.FromDate.DayNumber + 1)
            .Select(period.FromDate.AddDays).ToArray();
        var historicalDates = dates.Where(date => date < today).ToArray();
        var cached = await Task.WhenAll(historicalDates.Select(date => cache.GetAsync<DailyActivityDto>(Key(date), cancellationToken)));
        var rows = cached.Where(row => row is not null).ToDictionary(row => row!.Date, row => row!);
        var missing = historicalDates.Where(date => !rows.ContainsKey(date)).ToArray();
        if (missing.Length > 0)
        {
            var fetched = await repository.GetDailyActivityAsync(
                missing[0].ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                missing[^1].AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), now, cancellationToken);
            var byDate = fetched.ToDictionary(row => row.Date);
            foreach (var date in missing)
            {
                var row = byDate.GetValueOrDefault(date) ?? new() { Date = date, AggregatedAtUtc = now };
                rows[date] = row;
                await cache.SetAsync(Key(date), row, TimeSpan.FromHours(26), cancellationToken);
            }
        }

        if (dates.Contains(today))
        {
            var live = await repository.GetDailyActivityAsync(today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                today.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), now, cancellationToken);
            rows[today] = live.SingleOrDefault() ?? new() { Date = today, AggregatedAtUtc = now };
        }
        return dates.Select(date => rows[date]).ToList();
    }

    public async Task RefreshHistoricalAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var from = today.AddDays(-Math.Min(366, today.DayNumber));
        var fetched = await repository.GetDailyActivityAsync(from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), now, cancellationToken);
        var byDate = fetched.ToDictionary(row => row.Date);
        for (var date = from; date < today; date = date.AddDays(1))
        {
            var row = byDate.GetValueOrDefault(date) ?? new() { Date = date, AggregatedAtUtc = now };
            await cache.SetAsync(Key(date), row, TimeSpan.FromHours(26), cancellationToken);
        }
    }
}
