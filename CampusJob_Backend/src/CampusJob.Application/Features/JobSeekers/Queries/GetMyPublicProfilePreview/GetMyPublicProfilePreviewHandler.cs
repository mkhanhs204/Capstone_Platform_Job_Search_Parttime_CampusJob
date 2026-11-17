using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;

public class GetMyPublicProfilePreviewHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyPublicProfilePreviewHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<PublicProfilePreviewDto>> HandleAsync(
        GetMyPublicProfilePreviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Owner-only preview of application profile content; this query does not publish it.
        // Project only the preview contract, not the private workspace or CV.
        var skills = jobSeeker.JobSeekerSkills
            .OrderBy(selection => selection.Skill.Name)
            .ThenBy(selection => selection.SkillId)
            .Select(selection => new ProfileSkillDto(
                selection.SkillId, selection.Skill.Name, selection.ProficiencyLevel))
            .ToList();

        var portfolioMedia = jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .ThenBy(media => media.Id)
            .Select(media => new PortfolioMediaDto(
                media.Id, media.MediaType, media.MediaUrl, media.Caption, media.DisplayOrder))
            .ToList();

        var preview = new PublicProfilePreviewDto(
            jobSeeker.User.FullName,
            jobSeeker.User.AvatarUrl,
            jobSeeker.SelfIntroduction,
            skills,
            portfolioMedia)
        {
            WorkExperiences = jobSeeker.WorkExperiences
                .OrderByDescending(experience => experience.IsCurrent)
                .ThenByDescending(experience => experience.StartDate)
                .ThenByDescending(experience => experience.Id)
                .Select(ProfileWorkExperienceDto.From).ToList()
        };

        return Result<PublicProfilePreviewDto>.Success(preview);
    }
}
