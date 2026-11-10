using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record ProfileWorkspaceDto(
    string JobSeekerId,
    string? DisplayName,
    string? AvatarUrl,
    string? Address,
    ProfileLocationDto Location,
    string? SelfIntroduction,
    ProfileVisibility ProfileVisibility,
    DateTime? PublishedAtUtc,
    IReadOnlyList<ProfileSkillDto> Skills,
    IReadOnlyList<PortfolioMediaDto> PortfolioMedia,
    CurrentCvDto? CurrentCv)
{
    public IReadOnlyList<WorkExperienceDto> WorkExperiences { get; init; } = Array.Empty<WorkExperienceDto>();
}

public sealed record ProfileLocationDto(
    double Latitude,
    double Longitude);

public sealed record ProfileSkillDto(
    long SkillId,
    string Name,
    ProficiencyLevel? ProficiencyLevel);

public sealed record PortfolioMediaDto(
    long Id,
    PortfolioMediaType MediaType,
    string MediaUrl,
    string? Caption,
    int DisplayOrder);

public sealed record CurrentCvDto(
    long Id,
    string? OriginalFileName,
    DateTime UploadedAtUtc);
