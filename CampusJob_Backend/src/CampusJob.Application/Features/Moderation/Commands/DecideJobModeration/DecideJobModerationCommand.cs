namespace CampusJob.Application.Features.Moderation.Commands.DecideJobModeration;

public sealed record DecideJobModerationCommand(
    long JobId,
    string Decision,
    string? Note,
    string ModeratorId
);
