using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;

public class UpdateSelfIntroductionValidator
{
    public void Validate(UpdateSelfIntroductionCommand command)
    {
        var normalizedIntroduction = command.SelfIntroduction?.Trim();
        if (normalizedIntroduction is null ||
            normalizedIntroduction.Length <= JobSeeker.SelfIntroductionMaxLength)
            return;

        throw new AppException(ErrorCode.SelfIntroductionTooLong);
    }
}
