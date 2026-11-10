using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;

public class GetMyProfileWorkspaceHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyProfileWorkspaceHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<ProfileWorkspaceDto>> HandleAsync(
        GetMyProfileWorkspaceQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var skills = jobSeeker.JobSeekerSkills
            .OrderBy(jobSeekerSkill => jobSeekerSkill.Skill.Name)
            .ThenBy(jobSeekerSkill => jobSeekerSkill.SkillId)
            .Select(jobSeekerSkill => new ProfileSkillDto(
                jobSeekerSkill.SkillId,
                jobSeekerSkill.Skill.Name,
                jobSeekerSkill.ProficiencyLevel))
            .ToList();

        var portfolioMedia = jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .ThenBy(media => media.Id)
            .Select(media => new PortfolioMediaDto(
                media.Id,
                media.MediaType,
                media.MediaUrl,
                media.Caption,
                media.DisplayOrder))
            .ToList();

        var currentCv = jobSeeker.JobSeekerCv == null
            ? null
            : new CurrentCvDto(
                jobSeeker.JobSeekerCv.Id,
                jobSeeker.JobSeekerCv.OriginalFileName,
                jobSeeker.JobSeekerCv.UploadedAtUtc);

        var dto = new ProfileWorkspaceDto(
            jobSeeker.Id,
            jobSeeker.User.FullName,
            jobSeeker.User.AvatarUrl,
            jobSeeker.Address,
            new ProfileLocationDto(jobSeeker.Location.Y, jobSeeker.Location.X),
            jobSeeker.SelfIntroduction,
            jobSeeker.ProfileVisibility,
            jobSeeker.PublishedAtUtc,
            skills,
            portfolioMedia,
            currentCv)
        {
            WorkExperiences = jobSeeker.WorkExperiences
                .OrderByDescending(experience => experience.IsCurrent)
                .ThenByDescending(experience => experience.StartDate)
                .ThenByDescending(experience => experience.Id)
                .Select(WorkExperienceDto.From).ToList()
        };

        return Result<ProfileWorkspaceDto>.Success(dto);
    }
}
