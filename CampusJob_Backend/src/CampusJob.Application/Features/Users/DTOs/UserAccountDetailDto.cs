namespace CampusJob.Application.Features.Users.DTOs;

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
    DateTime UpdatedAtUtc
);
