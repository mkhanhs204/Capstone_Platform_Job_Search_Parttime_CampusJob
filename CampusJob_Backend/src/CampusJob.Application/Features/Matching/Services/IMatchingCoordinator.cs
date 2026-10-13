using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries;

namespace CampusJob.Application.Features.Matching.Services;

public interface IMatchingCoordinator
{
    Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default);
}
