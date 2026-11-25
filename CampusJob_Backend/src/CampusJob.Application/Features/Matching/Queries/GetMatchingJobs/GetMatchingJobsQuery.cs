namespace CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;

public record GetMatchingJobsQuery(
    string? JobSeekerId = null,
    double? Latitude = null,
    double? Longitude = null,
    decimal? PreferredSalary = null,
    string? PreferredCategory = null,
    int Limit = 10
);
