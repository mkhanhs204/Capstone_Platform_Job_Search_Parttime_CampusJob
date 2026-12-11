namespace CampusJob.Application.Features.SavedJobs.DTOs;

public record SavedJobDto(
    long JobId,
    string Title,
    string CompanyName,
    string? CompanyAvatarUrl,
    string Address,
    decimal? SalaryPerHour,
    bool Urgent,
    string JobStatus,
    bool IsExpired,
    DateTime SavedAtUtc,
    string? CategoryName = null
) : CampusJob.Application.Features.Applications.DTOs.ApplicationWorkDetailsDto
{
    public bool IsCompanyVerified { get; init; }
    public string? VerifiedEmployerType { get; init; }
    public string? VerificationBadgeLabel { get; init; }
    public bool IsHidden { get; init; }
    public bool IsAvailable { get; init; }
}
