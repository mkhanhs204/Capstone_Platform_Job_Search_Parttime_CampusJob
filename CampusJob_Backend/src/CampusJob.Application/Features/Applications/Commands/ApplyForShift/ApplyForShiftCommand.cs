namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public record ApplyForShiftCommand(
    string JobSeekerId,
    long JobTimeSlotId,
    string? CoverNote
);
