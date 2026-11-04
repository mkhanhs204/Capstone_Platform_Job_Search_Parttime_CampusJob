namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public sealed record ApplyForShiftCommand(
    long JobTimeSlotId,
    string? CoverNote = null,
    bool AttachCurrentCv = false
);
