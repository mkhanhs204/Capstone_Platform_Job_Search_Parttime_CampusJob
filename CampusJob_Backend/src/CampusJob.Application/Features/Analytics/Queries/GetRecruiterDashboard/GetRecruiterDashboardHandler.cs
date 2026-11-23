using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.Application.Features.Analytics.Queries.GetRecruiterDashboard;

public sealed class GetRecruiterDashboardHandler(
    IAnalyticsRepository analyticsRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<RecruiterDashboardDto>> HandleAsync(
        string? range = null,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var result = await analyticsRepository.GetRecruiterDashboardAsync(recruiterId, range, cancellationToken);
        return Result<RecruiterDashboardDto>.Success(result);
    }
}
