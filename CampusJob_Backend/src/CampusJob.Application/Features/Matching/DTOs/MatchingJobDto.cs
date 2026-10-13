namespace CampusJob.Application.Features.Matching.DTOs;

public record MatchingJobDto(
    Guid JobId,
    string Title,
    string CompanyName,
    string Category,
    decimal SalaryPerHour,
    double DistanceKm,
    double MatchScore
);
