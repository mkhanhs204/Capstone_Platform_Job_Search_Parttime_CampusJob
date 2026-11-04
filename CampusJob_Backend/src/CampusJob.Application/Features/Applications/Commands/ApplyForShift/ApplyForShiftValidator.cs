using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public class ApplyForShiftValidator
{
    public void Validate(ApplyForShiftCommand command)
    {
        if (command.JobTimeSlotId <= 0)
            throw new AppException(ErrorCode.ApplicationShiftIdInvalid);

        if (command.CoverNote != null && command.CoverNote.Length > 1000)
            throw new AppException(ErrorCode.ApplicationCoverNoteTooLong);
    }
}
