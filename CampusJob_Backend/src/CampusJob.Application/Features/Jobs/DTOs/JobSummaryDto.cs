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
);
