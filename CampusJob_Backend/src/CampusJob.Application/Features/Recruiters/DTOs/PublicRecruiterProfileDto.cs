using CampusJob.Application.Common.Models;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Recruiters.DTOs;

public sealed record PublicRecruiterProfileDto(
    string Id,
    string CompanyName,
    string? LogoUrl,
    string? CompanyAddress,
    string? Description,
    string? WebsiteUrl,
    string? EmployerType,
    bool IsVerified,
    string? VerificationBadgeLabel,
    int ActiveJobCount,
    PaginatedResult<PublicRecruiterJobDto> Jobs,
    double? Latitude = null,
    double? Longitude = null);

public sealed record PublicRecruiterJobDto(
    long Id,
    string Title,
    JobStatus Status,
    JobType JobType,
    SalaryType SalaryType,
    decimal? SalaryPerHour,
    string Address,
    bool IsRemote,
    bool Urgent,
    DateTime? Deadline,
    DateOnly? NextWorkDate,
    TimeSpan? NextStartTime,
    TimeSpan? NextEndTime);
