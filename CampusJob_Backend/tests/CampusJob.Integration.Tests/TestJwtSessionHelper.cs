using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CampusJob.Application.Abstractions.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Integration.Tests;

internal sealed class TestJwtSessionService : IAuthSessionService
{
    private readonly ConcurrentDictionary<string, long> _authVersions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _revokedSessions = new(StringComparer.Ordinal);

    public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(_authVersions.GetOrAdd(userId, 1L));

    public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(_authVersions.AddOrUpdate(userId, 2L, (_, current) => current + 1));

    public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
    {
        _revokedSessions.TryRemove(session.SessionId, out _);
        return Task.CompletedTask;
    }

    public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
        => Task.FromResult<AuthSessionData?>(null);

    public Task<bool> ValidateRequestSessionAsync(
        string sessionId,
        string userId,
        long tokenAuthVersion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(userId))
            return Task.FromResult(false);
        if (_revokedSessions.ContainsKey(sessionId))
            return Task.FromResult(false);

        var currentVersion = _authVersions.GetOrAdd(userId, 1L);
        return Task.FromResult(tokenAuthVersion == currentVersion);
    }

    public Task<bool> RotateRefreshTokenAsync(
        string sessionId,
        string expectedOldHash,
        string newHash,
        DateTime nowUtc,
        CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        _revokedSessions[sessionId] = 0;
        return Task.CompletedTask;
    }

    public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        _authVersions.AddOrUpdate(userId, 2L, (_, current) => current + 1);
        return Task.CompletedTask;
    }

    public Task<int> PurgeExpiredUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(0);

    public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        => Task.FromResult("123456");

    public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

internal static class TestJwtSessionHelper
{
    public static IServiceCollection AddTestJwtSession(this IServiceCollection services)
    {
        services.AddSingleton<IAuthSessionService, TestJwtSessionService>();
        return services;
    }

    public static Claim[] CreateClaims(
        string userId,
        string role,
        string? sessionId = null,
        long authVersion = 1L) =>
    [
        new Claim(ClaimTypes.NameIdentifier, userId),
        new Claim(ClaimTypes.Role, role),
        new Claim("sid", string.IsNullOrWhiteSpace(sessionId) ? $"test-sid-{userId}" : sessionId),
        new Claim("av", authVersion.ToString())
    ];

    public static string WriteToken(
        string issuer,
        string audience,
        string signingKey,
        string userId,
        string role,
        bool expired = false,
        string? sessionId = null,
        long authVersion = 1L)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer,
            audience,
            CreateClaims(userId, role, sessionId, authVersion),
            notBefore: now.AddHours(-2),
            expires: expired ? now.AddHours(-1) : now.AddHours(1),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
