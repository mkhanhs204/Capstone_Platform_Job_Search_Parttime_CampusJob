namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobSummaryDto(
    long Id,
    string Title,
    string CompanyName,
    string? CompanyAvatarUrl,
    int CategoryId,
    string CategoryName,
    string Address,
    double Latitude,
    double Longitude,
    decimal? SalaryPerHour,
    bool Urgent,
    double? DistanceKm,
    DateOnly? NextWorkDate,
    TimeSpan? NextStartTime,
    TimeSpan? NextEndTime,
    int AvailableShiftsCount,
    double? MatchScore,
    bool IsSaved,
    DateTime CreatedAtUtc
) {
    public CampusJob.Domain.Enums.JobType JobType { get; init; }
    public bool IsRemote { get; init; }
    public DateTime? Deadline { get; init; }
    public CampusJob.Domain.Enums.SalaryType SalaryType { get; init; }
    public string? CoverImageUrl { get; init; }
    public bool IsCompanyVerified { get; init; }
    public string? VerifiedEmployerType { get; init; }
    public string? VerificationBadgeLabel { get; init; }
}