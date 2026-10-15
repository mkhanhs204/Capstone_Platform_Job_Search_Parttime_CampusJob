using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Matching.DTOs;

namespace CampusJob.Application.Features.Matching.Queries;

public record GetMatchingJobsQuery(
    string JobSeekerId,
    double Latitude,
    double Longitude,
    decimal PreferredSalary,
    string? PreferredCategory,
    int Limit = 10
);

public class GetMatchingJobsHandler
{
    private readonly Services.IMatchingCoordinator _coordinator;

    public GetMatchingJobsHandler(Services.IMatchingCoordinator coordinator)
    {
        _coordinator = coordinator;
    }

    public async Task<Result<IReadOnlyList<MatchingJobDto>>> HandleAsync(GetMatchingJobsQuery query, CancellationToken cancellationToken = default)
    {
        var results = await _coordinator.GetRecommendationsAsync(query, cancellationToken);
        return Result<IReadOnlyList<MatchingJobDto>>.Success(results);
    }
}
