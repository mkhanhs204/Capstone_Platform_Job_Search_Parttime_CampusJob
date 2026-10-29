using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Services;

internal static class AuthSignIn
{
    public static void EnsureActive(User user)
    {
        if (user.AccountStatus == AccountStatus.PendingVerification)
            throw new AppException(ErrorCode.AccountNotVerified);
        if (user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
    }

    public static async Task<AuthTokensResultDto> CreateAsync(
        User user, string clientType, ITokenService tokens, IAuthSessionService sessions,
        CancellationToken cancellationToken)
    {
        EnsureActive(user);
        var authVersion = await sessions.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);
        var refresh = tokens.GenerateRefreshToken();
        var role = user.Role.Name.ToUpperInvariant();
        var accessToken = tokens.GenerateAccessToken(user, role, refresh.SessionId, authVersion);
        var now = DateTime.UtcNow;

        await sessions.CreateSessionAsync(new AuthSessionData(
            refresh.SessionId, user.Id, refresh.HashedToken,
            string.IsNullOrWhiteSpace(clientType) ? "WEB" : clientType.ToUpperInvariant(),
            authVersion, now, refresh.ExpiresAtUtc, now), cancellationToken);

        return new AuthTokensResultDto(accessToken, refresh.RawToken, tokens.AccessTokenExpirySeconds,
            refresh.ExpiresAtUtc, new UserAuthDto(user.Id, user.Username, user.Email, user.FullName,
                role, user.AccountStatus.ToString().ToUpperInvariant(), user.AvatarUrl));
    }
}
