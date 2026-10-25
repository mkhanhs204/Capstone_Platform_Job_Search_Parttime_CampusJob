namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount;

public record CreateUserAccountCommand(
    string Username,
    string Email,
    string FullName,
    string Password,
    string Role,
    string? PhoneNumber = null
);
