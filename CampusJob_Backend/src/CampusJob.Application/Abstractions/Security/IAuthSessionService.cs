namespace CampusJob.Application.Abstractions.Security
{
    public record AuthSessionData(
        string SessionId,
        string UserId,
        string RefreshTokenHash,
        string ClientType,
        long AuthVersion,
        DateTime IssuedAtUtc,
        DateTime ExpiresAtUtc,
        DateTime LastRotatedAtUtc,
        string? PreviousRefreshTokenHash = null
        );

    public enum OtpPurpose
    {
        EmailVerification,
        PasswordReset,
        PhoneVerification

    }
    public interface IAuthSessionService
    {
        //// --- Quản lý Auth Version (thu hồi mọi phiên trong O(1)) 
        Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);
        Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);

        // --- Quản lý Session (Tối đa 5 thiết bị đồng thời/user)
        Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default);
        Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default);
        Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default);
        Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default);
        Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default);
        Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default);
        Task<long> RevokeOtherUserSessionsAsync(string userId, string currentSessionId, CancellationToken cancellationToken = default) => Task.FromResult(0L);
        Task<int> PurgeExpiredUserSessionsAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(0);


        // --- Quản lý OTP (TTL 5 phút, tối đa 5 lần thử sai, chờ 60s mới được gửi lại)
        Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default);
        Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default);

        //// --- Chống Brute-Force Login (Tối đa 5 lần sai / 15 phút/ tài khoản)
        Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default);
        Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default);
        Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default);
    }
}
