namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public record ApplyForShiftCommand(
    Guid JobSeekerId,
    Guid JobTimeSlotId,
    string? CoverNote
);
