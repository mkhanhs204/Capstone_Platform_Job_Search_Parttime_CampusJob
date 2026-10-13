using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public class ApplyForShiftValidator
{
    public void Validate(ApplyForShiftCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.JobSeekerId) || command.JobSeekerId.Length > 50)
            errors[nameof(command.JobSeekerId)] = new[] { "JobSeekerId is required." };

        if (command.JobTimeSlotId <= 0)
            errors[nameof(command.JobTimeSlotId)] = new[] { "JobTimeSlotId is required." };

        if (command.CoverNote != null && command.CoverNote.Length > 1000)
            errors[nameof(command.CoverNote)] = new[] { "Cover note cannot exceed 1000 characters." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
