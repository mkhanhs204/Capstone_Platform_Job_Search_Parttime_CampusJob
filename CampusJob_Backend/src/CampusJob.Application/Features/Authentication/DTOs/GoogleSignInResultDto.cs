namespace CampusJob.Application.Features.Authentication.DTOs;

public sealed record GoogleSignInResultDto(
    string Status,
    AuthTokensResultDto? Auth = null,
    string? Ticket = null,
    string? Email = null,
    string? FullName = null,
    DateTime? ExpiresAtUtc = null,
    string? BindingToken = null);
