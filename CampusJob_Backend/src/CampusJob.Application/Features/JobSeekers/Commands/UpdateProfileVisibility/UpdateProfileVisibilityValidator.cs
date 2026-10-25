using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;

public class UpdateProfileVisibilityValidator
{
    public void Validate(UpdateProfileVisibilityCommand command)
    {
        if (!command.ProfileVisibility.HasValue)
            throw new AppException(ErrorCode.ProfileVisibilityRequired);

        if (!Enum.IsDefined(command.ProfileVisibility.Value))
            throw new AppException(ErrorCode.ProfileVisibilityInvalid);
    }
}
