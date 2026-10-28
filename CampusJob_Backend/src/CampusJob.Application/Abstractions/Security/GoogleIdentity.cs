namespace CampusJob.Application.Abstractions.Security;

public sealed record GoogleIdentity(
    string Subject,
    string Email,
    bool EmailVerified,
    string? HostedDomain,
    string? FullName,
    string? AvatarUrl,
    string? Nonce);