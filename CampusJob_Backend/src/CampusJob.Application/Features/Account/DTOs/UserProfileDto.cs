using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Account.DTOs;

public sealed record UserProfileDto(
    string Id,
    string Username,
    string Email,
    string? FullName,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    Gender? Gender,
    string? AvatarUrl,
    string Role,
    string AccountStatus,
    bool IsEmailVerified,
    DateTime CreatedAtUtc,
    bool IsPhoneVerified = false
);
