using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Account.Commands.UpdateProfile;

public sealed record UpdateMyProfileCommand(
    string FullName,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    Gender? Gender
);
