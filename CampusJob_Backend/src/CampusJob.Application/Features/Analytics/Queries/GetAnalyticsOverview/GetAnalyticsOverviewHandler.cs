using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Services;

namespace CampusJob.Application.Features.Analytics.Queries.GetAnalyticsOverview;

public sealed class GetAnalyticsOverviewHandler(AnalyticsAccessGuard access, HybridAnalyticsAggregator aggregator)
{
    public async Task<Result<AnalyticsOverviewDto>> HandleAsync(GetAnalyticsOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(cancellationToken: cancellationToken);
        return Result<AnalyticsOverviewDto>.Success(
            await aggregator.GetOverviewAsync(query.From, query.To, cancellationToken));
    }
}
