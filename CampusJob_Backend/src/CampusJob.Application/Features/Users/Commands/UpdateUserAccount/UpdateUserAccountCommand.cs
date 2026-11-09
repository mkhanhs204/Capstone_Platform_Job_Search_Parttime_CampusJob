using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount;

public record UpdateUserAccountCommand(
    string UserId,
    string Username,
    string Email,
    string FullName,
    string? PhoneNumber = null,
    DateOnly? DateOfBirth = null,
    Gender? Gender = null,
    string? Role = null,
    string? Reason = null
);
