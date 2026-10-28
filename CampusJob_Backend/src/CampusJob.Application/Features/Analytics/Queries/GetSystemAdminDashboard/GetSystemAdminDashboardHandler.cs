using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Queries.GetSystemAdminDashboard;

public sealed class GetSystemAdminDashboardHandler(AnalyticsAccessGuard access, AnalyticsQueryValidator validator,
    IAnalyticsRepository repository, IClock clock)
{
    public async Task<Result<SystemAdminDashboardDto>> HandleAsync(GetSystemAdminDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(adminOnly: true, cancellationToken: cancellationToken);
        var period = validator.Validate(query);
        return Result<SystemAdminDashboardDto>.Success(
            await repository.GetSystemAdminDashboardAsync(period, clock.UtcNow, cancellationToken));
    }
}
