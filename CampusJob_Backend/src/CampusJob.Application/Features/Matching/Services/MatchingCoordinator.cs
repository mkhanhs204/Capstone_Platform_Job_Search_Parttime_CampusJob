using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Matching.Services;

public class MatchingCoordinator : IMatchingCoordinator
{
    private readonly IJobRepository _jobRepository;
    private readonly MatchingScoreCalculator _calculator;

    public MatchingCoordinator(IJobRepository jobRepository)
    {
        _jobRepository = jobRepository;
        _calculator = new MatchingScoreCalculator();
    }

    public async Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var activeJobs = await _jobRepository.GetActiveJobsAsync(cancellationToken);
        var seekerLocation = new GeoLocation(query.Latitude, query.Longitude);

        var list = new List<MatchingJobDto>();

        foreach (var job in activeJobs)
        {
            var categoryName = job.Category?.Name ?? string.Empty;
            var isCategoryMatch = string.Equals(categoryName, query.PreferredCategory, StringComparison.OrdinalIgnoreCase);
            var jobLocation = job.Location != null ? new GeoLocation(job.Location.Y, job.Location.X) : new GeoLocation(0, 0);
            var salary = job.Salary ?? 0m;

            var score = _calculator.CalculateScore(
                seekerLocation,
                jobLocation,
                salary,
                query.PreferredSalary,
                isCategoryMatch);

            var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);

            list.Add(new MatchingJobDto(
                job.Id,
                job.Title,
                job.Recruiter?.CompanyName ?? string.Empty,
                categoryName,
                salary,
                distanceKm,
                score
            ));
        }

        return list.OrderByDescending(x => x.MatchScore).Take(query.Limit).ToList();
    }
}
