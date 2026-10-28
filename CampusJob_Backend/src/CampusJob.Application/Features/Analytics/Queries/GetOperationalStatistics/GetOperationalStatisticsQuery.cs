namespace CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;

public sealed class GetOperationalStatisticsQuery : AnalyticsDateRangeQuery
{
    public string? Role { get; set; }
}
