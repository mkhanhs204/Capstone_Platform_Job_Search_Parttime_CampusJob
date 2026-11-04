using CampusJob.Domain.Services;

namespace CampusJob.Application.Features.Matching.DTOs;

public record MatchingJobDto(
    long JobId,
    string Title,
    string CompanyName,
    string Category,
    decimal SalaryPerHour,
    double DistanceKm,
    double MatchScore,
    ScoreExplanation? Explanation = null
);
