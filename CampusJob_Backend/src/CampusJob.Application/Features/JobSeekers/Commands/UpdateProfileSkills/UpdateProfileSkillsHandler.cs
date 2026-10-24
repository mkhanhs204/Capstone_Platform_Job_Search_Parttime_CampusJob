using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;

public class UpdateProfileSkillsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerSkillRepository _skillRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UpdateProfileSkillsValidator _validator;

    public UpdateProfileSkillsHandler(
        ICurrentUser currentUser,
        IJobSeekerSkillRepository skillRepository,
        IUnitOfWork unitOfWork,
        UpdateProfileSkillsValidator validator)
    {
        _currentUser = currentUser;
        _skillRepository = skillRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<ProfileSkillDto>>> HandleAsync(
        UpdateProfileSkillsCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        _validator.Validate(command);
        var selections = command.Skills!;

        var jobSeeker = await _skillRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var selectedIds = selections.Select(skill => skill.SkillId).ToHashSet();
        var catalogue = await _skillRepository.GetByIdsAsync(selectedIds, cancellationToken);
        var skillsById = catalogue.ToDictionary(skill => skill.Id);
        if (!selectedIds.SetEquals(skillsById.Keys))
            throw new AppException(ErrorCode.ProfileSkillNotInCatalogue);

        // Validate the complete replacement before changing any tracked entities.
        var removedSkills = jobSeeker.JobSeekerSkills
            .Where(skill => !selectedIds.Contains(skill.SkillId)).ToList();
        foreach (var removedSkill in removedSkills)
        {
            jobSeeker.RemoveSkill(removedSkill.SkillId);
            _skillRepository.Remove(removedSkill);
        }

        foreach (var selection in selections)
            jobSeeker.SetSkill(skillsById[selection.SkillId], selection.ProficiencyLevel);

        // One SaveChanges commits additions, removals and level updates together.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        IReadOnlyList<ProfileSkillDto> skills = selections
            .OrderBy(selection => skillsById[selection.SkillId].Name)
            .ThenBy(selection => selection.SkillId)
            .Select(selection => new ProfileSkillDto(
                selection.SkillId, skillsById[selection.SkillId].Name, selection.ProficiencyLevel))
            .ToList();

        return Result<IReadOnlyList<ProfileSkillDto>>.Success(skills);
    }
}
