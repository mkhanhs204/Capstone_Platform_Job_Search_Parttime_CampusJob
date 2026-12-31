namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public sealed record ApplyForShiftCommand(
    long? JobTimeSlotId = null,
    string? CoverNote = null,
    bool AttachCurrentCv = false,
    long? JobId = null,
    long? JobRecurringShiftId = null,
    bool AiScreeningConsent = false
);
