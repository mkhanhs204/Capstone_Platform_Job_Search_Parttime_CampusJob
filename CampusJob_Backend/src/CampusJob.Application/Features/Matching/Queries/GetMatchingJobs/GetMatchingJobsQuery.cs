namespace CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;

public record GetMatchingJobsQuery(
    string? JobSeekerId = null,
    double Latitude = 21.0285,
    double Longitude = 105.8542,
    decimal PreferredSalary = 25000m,
    string? PreferredCategory = null,
    int Limit = 10
);
