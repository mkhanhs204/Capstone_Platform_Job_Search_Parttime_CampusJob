using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Services;

namespace CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;

public class GetMatchingJobsHandler
{
    private readonly IMatchingCoordinator _coordinator;
    private readonly ICurrentUser _currentUser;

    public GetMatchingJobsHandler(
        IMatchingCoordinator coordinator,
        ICurrentUser currentUser)
    {
        _coordinator = coordinator;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<MatchingJobDto>>> HandleAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var jobSeekerId = query.JobSeekerId;
        if (string.IsNullOrWhiteSpace(jobSeekerId) && _currentUser.IsAuthenticated)
        {
            jobSeekerId = _currentUser.UserId;
        }

        var effectiveQuery = query with { JobSeekerId = jobSeekerId };
        var results = await _coordinator.GetRecommendationsAsync(effectiveQuery, cancellationToken);
        return Result<IReadOnlyList<MatchingJobDto>>.Success(results);
    }
}
