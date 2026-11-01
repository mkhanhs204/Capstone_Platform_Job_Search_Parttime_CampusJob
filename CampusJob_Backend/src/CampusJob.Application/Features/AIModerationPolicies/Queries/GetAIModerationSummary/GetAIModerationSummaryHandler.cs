using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;

namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationSummary;

public sealed class GetAIModerationSummaryHandler(AnalyticsAccessGuard access,
    IAIModerationPolicyRepository repository, IClock clock)
{
    public async Task<Result<AIModerationSummaryDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(adminOnly: true, cancellationToken: cancellationToken);
        return Result<AIModerationSummaryDto>.Success(await repository.GetSummaryAsync(clock.UtcNow, cancellationToken));
    }
}
