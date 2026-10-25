using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;

namespace CampusJob.Application.Features.Analytics.Queries.GetManagerDashboard;

public sealed class GetManagerDashboardHandler(GetOperationalStatisticsHandler statistics, IAnalyticsRepository repository)
{
    public async Task<Result<ManagerDashboardDto>> HandleAsync(GetManagerDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        // The statistics handler checks current database access before either repository is read.
        var summary = (await statistics.HandleAsync(new() { FromDate = query.FromDate, ToDate = query.ToDate }, cancellationToken)).Value;
        var attention = await repository.GetManagerSnapshotAsync(cancellationToken);
        return Result<ManagerDashboardDto>.Success(new(summary.Period, summary.GeneratedAtUtc, attention, summary));
    }
}
