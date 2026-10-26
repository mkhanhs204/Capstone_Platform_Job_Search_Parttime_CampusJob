using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Services;

public interface IAnalyticsAggregator
{
    Task<IReadOnlyList<DailyActivityDto>> GetActivityAsync(AnalyticsPeriod period, CancellationToken cancellationToken = default);
    Task RefreshHistoricalAsync(CancellationToken cancellationToken = default);
}
