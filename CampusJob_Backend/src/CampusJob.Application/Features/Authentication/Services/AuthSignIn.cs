using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Services;

internal static class AuthSignIn
{
    private static readonly HashSet<string> MobileAllowedRoles =
        new(StringComparer.OrdinalIgnoreCase) { "JOBSEEKER", "RECRUITER" };

    public static string NormalizeClientType(string? clientType) =>
        string.IsNullOrWhiteSpace(clientType) ? "WEB" : clientType.Trim().ToUpperInvariant();

    public static bool IsMobileClient(string? clientType) =>
        string.Equals(clientType?.Trim(), "MOBILE", StringComparison.OrdinalIgnoreCase);

    public static void EnsureActive(User user)
    {
        if (user.AccountStatus == AccountStatus.PendingVerification)
            throw new AppException(ErrorCode.AccountNotVerified);
        if (user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
    }

    public static void EnsureAllowedForClient(User user, string? clientType)
    {
        if (!IsMobileClient(clientType)) return;
        var roleName = user.Role?.Name?.Trim();
        if (string.IsNullOrEmpty(roleName) || !MobileAllowedRoles.Contains(roleName))
            throw new AppException(ErrorCode.MobileRoleNotAllowed);
    }

    public static async Task<AuthTokensResultDto> CreateAsync(
        User user, string clientType, ITokenService tokens, IAuthSessionService sessions,
        CancellationToken cancellationToken)
    {
        EnsureActive(user);
        var normalizedClientType = NormalizeClientType(clientType);
        EnsureAllowedForClient(user, normalizedClientType);
        var authVersion = await sessions.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);
        var refresh = tokens.GenerateRefreshToken();
        var role = user.Role.Name.ToUpperInvariant();
        var accessToken = tokens.GenerateAccessToken(user, role, refresh.SessionId, authVersion);
        var now = DateTime.UtcNow;

        await sessions.CreateSessionAsync(new AuthSessionData(
            refresh.SessionId, user.Id, refresh.HashedToken,
            normalizedClientType,
            authVersion, now, refresh.ExpiresAtUtc, now), cancellationToken);

        return new AuthTokensResultDto(accessToken, refresh.RawToken, tokens.AccessTokenExpirySeconds,
            refresh.ExpiresAtUtc, new UserAuthDto(user.Id, user.Username, user.Email, user.FullName,
                role, user.AccountStatus.ToString().ToUpperInvariant(), user.AvatarUrl));
    }
}
