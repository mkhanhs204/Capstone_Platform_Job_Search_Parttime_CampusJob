using CampusJob.Domain.Enums;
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
    ScoreExplanation? Explanation = null,
    bool Urgent = false,
    string? Address = null,
    string? CompanyAvatarUrl = null,
    int AvailableShiftsCount = 0,
    TimeSpan? NextStartTime = null,
    TimeSpan? NextEndTime = null,
    JobType JobType = JobType.SpecificShift,
    bool IsRemote = false,
    DateTime? Deadline = null,
    SalaryType SalaryType = SalaryType.Hourly,
    decimal? Salary = null,
    string? SalaryDisplay = null
) {
    public bool IsCompanyVerified { get; init; }
    public string? VerifiedEmployerType { get; init; }
    public string? VerificationBadgeLabel { get; init; }
}
