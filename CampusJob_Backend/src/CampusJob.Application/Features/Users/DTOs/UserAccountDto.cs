namespace CampusJob.Application.Features.Users.DTOs;

public record UserAccountDto(
    string Id,
    string Username,
    string? FullName,
    string Email,
    string Role,
    string AccountStatus,
    DateTime CreatedAtUtc
);
