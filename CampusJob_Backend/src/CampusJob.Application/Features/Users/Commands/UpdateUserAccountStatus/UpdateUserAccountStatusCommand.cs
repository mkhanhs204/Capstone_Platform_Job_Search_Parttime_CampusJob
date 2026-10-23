namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;

public record UpdateUserAccountStatusCommand(
    string UserId,
    string Status,
    string Reason
);
