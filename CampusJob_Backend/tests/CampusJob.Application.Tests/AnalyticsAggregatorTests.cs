using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Application.Features.Analytics.Services;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

public sealed class AnalyticsAggregatorTests
{
    private static readonly DateTime Now = new(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetActivity_ReusesHistoricalDaysAndAlwaysFetchesToday()
    {
        var repository = new ActivityRepository();
        var cache = new MemoryCache();
        var aggregator = new AnalyticsAggregator(repository, cache, new FixedClock());
        var period = new AnalyticsPeriod(new(2026, 10, 20), new(2026, 10, 21));
        var first = await aggregator.GetActivityAsync(period);
        repository.TodayApplications = 7;
        var second = await aggregator.GetActivityAsync(period);

        Assert.Equal(3, repository.Reads.Count);
        Assert.Equal(Now.Date.AddDays(-1), repository.Reads[0].From);
        Assert.Equal(Now.Date, repository.Reads[0].To);
        Assert.Equal(Now.Date, repository.Reads[2].From);
        Assert.Equal(2, first.Count);
        Assert.Equal(1, first[1].Applications);
        Assert.Equal(7, second[1].Applications);
        Assert.Single(cache.Values);
        Assert.DoesNotContain(cache.Values.Keys, key => key.EndsWith("20261021"));
    }

    [Fact]
    public async Task RefreshHistorical_RefreshesChangedOutcomesWithoutCachingToday()
    {
        var repository = new ActivityRepository();
        var cache = new MemoryCache();
        var aggregator = new AnalyticsAggregator(repository, cache, new FixedClock());
        var period = new AnalyticsPeriod(new(2026, 10, 20), new(2026, 10, 20));
        var first = await aggregator.GetActivityAsync(period);
        repository.HistoricalCompletions = 1;
        await aggregator.RefreshHistoricalAsync();
        var refreshed = await aggregator.GetActivityAsync(period);

        Assert.Equal(0, first.Single().CompletedApplications);
        Assert.Equal(1, refreshed.Single().CompletedApplications);
        Assert.Equal(2, repository.Reads.Count);
        Assert.Equal(366, cache.Values.Count);
        Assert.All(cache.Values.Values, value => Assert.True(((DailyActivityDto)value).Date < DateOnly.FromDateTime(Now)));
    }

    [Fact]
    public async Task MissingData_IsZeroFilledButDatabaseFailureIsNotCachedAsZero()
    {
        var repository = new ActivityRepository { Fail = true };
        var cache = new MemoryCache();
        var aggregator = new AnalyticsAggregator(repository, cache, new FixedClock());
        var period = new AnalyticsPeriod(new(2026, 10, 18), new(2026, 10, 20));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aggregator.GetActivityAsync(period));
        Assert.Empty(cache.Values);
        repository.Fail = false;
        var result = await aggregator.GetActivityAsync(period);
        Assert.Equal(3, result.Count);
        Assert.Equal(0, result[0].Applications);
        Assert.Equal(0, result[1].Applications);
        Assert.Equal(2, result[2].Applications);
    }

    [Fact]
    public void Validator_UsesRequestedEndDateForDefaultsAndRejectsUnboundedQueries()
    {
        var validator = new AnalyticsQueryValidator(new FixedClock());
        Assert.Equal(new AnalyticsPeriod(new(2026, 9, 22), new(2026, 10, 21)), validator.Validate(new AnalyticsDateRangeQuery()));
        Assert.Equal(new AnalyticsPeriod(new(2026, 9, 1), new(2026, 9, 30)),
            validator.Validate(new AnalyticsDateRangeQuery { ToDate = new(2026, 9, 30) }));
        var invalidRange = Assert.Throws<AppException>(() => validator.Validate(new AnalyticsDateRangeQuery { FromDate = new(2025, 10, 20) }));
        Assert.Same(ErrorCode.AnalyticsDateRangeInvalid, invalidRange.ErrorCode);
        var invalidPage = Assert.Throws<AppException>(() => validator.Validate(new GetJobPostingPerformanceQuery { PageNumber = int.MaxValue }));
        Assert.Same(ErrorCode.AnalyticsPaginationInvalid, invalidPage.ErrorCode);
    }

    [Fact]
    public async Task EarlyMorningVietnamTime_AllowsVietnamTodayWithoutFailingValidatorOrAggregator()
    {
        // 00:48 Vietnam time (UTC+7) on 2026-12-15 is still 17:48 UTC on 2026-12-14.
        var earlyMorningClock = new CustomClock(new(2026, 12, 14, 17, 48, 0, DateTimeKind.Utc));
        var validator = new AnalyticsQueryValidator(earlyMorningClock);

        var period = validator.Validate(new AnalyticsDateRangeQuery
        {
            FromDate = new(2026, 12, 9),
            ToDate = new(2026, 12, 15)
        });
        Assert.Equal(new(2026, 12, 9), period.FromDate);
        Assert.Equal(new(2026, 12, 15), period.ToDate);

        var futureError = Assert.Throws<AppException>(() => validator.Validate(new AnalyticsDateRangeQuery
        {
            ToDate = new(2026, 12, 16)
        }));
        Assert.Same(ErrorCode.AnalyticsFutureDateInvalid, futureError.ErrorCode);

        var repository = new ActivityRepository();
        var cache = new MemoryCache();
        var aggregator = new AnalyticsAggregator(repository, cache, earlyMorningClock);
        var activity = await aggregator.GetActivityAsync(period);
        Assert.Equal(7, activity.Count);
        Assert.Equal(new(2026, 12, 15), activity[^1].Date);
        Assert.DoesNotContain(cache.Values.Keys, key => key.EndsWith("20261214") || key.EndsWith("20261215"));
    }

    private sealed class FixedClock : IClock { public DateTime UtcNow => Now; }
    private sealed class CustomClock(DateTime utcNow) : IClock { public DateTime UtcNow => utcNow; }

    private sealed class MemoryCache : ICacheService
    {
        public Dictionary<string, object> Values { get; } = [];
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Values.TryGetValue(key, out var value) ? (T)value : default);
        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            Values[key] = value!;
            return Task.CompletedTask;
        }
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) { Values.Remove(key); return Task.CompletedTask; }
        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(Values.ContainsKey(key));
    }

    private sealed class ActivityRepository : IAnalyticsRepository
    {
        public Task<AdminReportDto> GetAdminReportAsync(AnalyticsPeriod period, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<AnalyticsCounts> CalculateAsync(DateTime fromUtc, DateTime toUtcExclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<DailyAnalyticsSnapshot>> GetSnapshotsAsync(DateOnly fromDate, DateOnly toDateExclusive,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpsertSnapshotAsync(DailyAnalyticsSnapshot snapshot, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<DateOnly?> GetFirstSourceDateAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public List<(DateTime From, DateTime To)> Reads { get; } = [];
        public int TodayApplications { get; set; } = 1;
        public int HistoricalCompletions { get; set; }
        public bool Fail { get; set; }
        public Task<IReadOnlyList<DailyActivityDto>> GetDailyActivityAsync(DateTime fromUtc, DateTime toUtcExclusive,
            DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            Reads.Add((fromUtc, toUtcExclusive));
            if (Fail) throw new InvalidOperationException("Database unavailable");
            var rows = new[]
            {
                new DailyActivityDto { Date = new(2026, 10, 20), AggregatedAtUtc = nowUtc, Applications = 2, CompletedApplications = HistoricalCompletions },
                new DailyActivityDto { Date = new(2026, 10, 21), AggregatedAtUtc = nowUtc, Applications = TodayApplications }
            };
            return Task.FromResult<IReadOnlyList<DailyActivityDto>>(rows.Where(row =>
                row.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) >= fromUtc &&
                row.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) < toUtcExclusive).ToList());
        }
        public Task<ManagerDashboardSnapshotDto> GetManagerSnapshotAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<SystemAdminDashboardDto> GetSystemAdminDashboardAsync(AnalyticsPeriod period, DateTime nowUtc,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> GetActiveUsersAsync(string? role, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JobPostingPerformanceDto> GetJobPostingPerformanceAsync(GetJobPostingPerformanceQuery query,
            AnalyticsPeriod period, DateTime nowUtc, int? exportLimit = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
