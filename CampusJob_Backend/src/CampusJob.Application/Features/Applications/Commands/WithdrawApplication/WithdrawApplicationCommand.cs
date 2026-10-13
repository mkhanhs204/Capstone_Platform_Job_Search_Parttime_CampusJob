namespace CampusJob.Application.Features.Applications.Commands.WithdrawApplication;

public record WithdrawApplicationCommand(Guid ApplicationId, Guid JobSeekerId);
