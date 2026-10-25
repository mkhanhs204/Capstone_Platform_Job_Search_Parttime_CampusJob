namespace CampusJob.Application.Features.Analytics.Queries.GetAnalyticsOverview;

public sealed class GetAnalyticsOverviewQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}
