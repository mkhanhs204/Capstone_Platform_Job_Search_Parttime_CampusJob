namespace CampusJob.Application.Features.Users.DTOs;

public record RecruiterAccountProfileDto(string CompanyName, string? RepresentativeName, string? CompanyAddress);

public record UserAccountDetailDto(
    string Id,
    string Username,
    string Email,
    string? FullName,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    string? Gender,
    string? AvatarUrl,
    string Role,
    string AccountStatus,
    DateTime? EmailVerifiedAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    RecruiterAccountProfileDto? RecruiterProfile = null,
    DateTime? LastLoginAtUtc = null
);
