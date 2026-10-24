using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;

public class UpdateProfileSkillsValidator
{
    public void Validate(UpdateProfileSkillsCommand command)
    {
        if (command.Skills is null)
            throw new AppException(ErrorCode.ProfileSkillsRequired);

        if (command.Skills.Any(skill => skill is null || skill.SkillId <= 0))
            throw new AppException(ErrorCode.ProfileSkillIdInvalid);

        if (command.Skills.Select(skill => skill.SkillId).Distinct().Count() != command.Skills.Count)
            throw new AppException(ErrorCode.ProfileSkillDuplicateIds);

        if (command.Skills.Any(skill => skill.ProficiencyLevel.HasValue &&
                                      !Enum.IsDefined(skill.ProficiencyLevel.Value)))
            throw new AppException(ErrorCode.ProfileSkillProficiencyInvalid);
    }
}
