namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record PublicProfilePreviewDto(
    string? DisplayName,
    string? AvatarUrl,
    string? SelfIntroduction,
    IReadOnlyList<ProfileSkillDto> Skills,
    IReadOnlyList<PortfolioMediaDto> PortfolioMedia)
{
    public IReadOnlyList<ProfileWorkExperienceDto> WorkExperiences { get; init; } = Array.Empty<ProfileWorkExperienceDto>();
}
