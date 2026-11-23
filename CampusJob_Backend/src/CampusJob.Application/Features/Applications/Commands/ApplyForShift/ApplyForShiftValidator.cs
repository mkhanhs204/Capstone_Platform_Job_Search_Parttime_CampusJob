using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public class ApplyForShiftValidator
{
    public void Validate(ApplyForShiftCommand command)
    {
        if (command.JobTimeSlotId is <= 0)
            throw new AppException(ErrorCode.ApplicationShiftIdInvalid);

        if (command.JobId is <= 0 || command.JobRecurringShiftId is <= 0 ||
            command.JobTimeSlotId.HasValue && command.JobRecurringShiftId.HasValue ||
            !command.JobTimeSlotId.HasValue && !command.JobId.HasValue)
            throw new AppException(ErrorCode.ApplicationTargetInvalid);

        if (command.CoverNote != null && command.CoverNote.Length > 1000)
            throw new AppException(ErrorCode.ApplicationCoverNoteTooLong);
    }
}
