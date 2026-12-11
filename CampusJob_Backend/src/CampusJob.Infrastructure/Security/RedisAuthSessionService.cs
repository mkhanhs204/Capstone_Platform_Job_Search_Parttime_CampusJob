using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
namespace CampusJob.Infrastructure.Security
{
    public class RedisAuthSessionService : IAuthSessionService
    {
        private readonly ICacheService _cache;
        private readonly string _pepper;
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> KeyLocks = new(StringComparer.Ordinal);

        private static SemaphoreSlim GetLock(string key) => KeyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));

        private const int MaxOtpAttempts = 5;
        private const int MaxConcurrentSessionsPerUser = 5;
        private const int MaxLoginFailures = 5;

        private static string UserVersionKey(string uid) => $"auth:user:{uid}:version";
        private static string SessionKey(string sid) => $"auth:session:{sid}";
        private static string UserSessionsKey(string uid) => $"auth:user:{uid}:sessions";
        private string LoginFailureKey(string email) => $"rl:login:{ComputeHmac(email)}";

        // Cấu trúc lưu OTP trong Redis
        private record OtpCacheEntry(
            string OtpHash,
            int FailedAttempts,
            DateTime CreatedAtUtc,
            DateTime ExpiresAtUtc
            );


        public RedisAuthSessionService(ICacheService cache, IConfiguration configuration)
        {
            _cache = cache;
            _pepper = configuration["Jwt:SecretKey"] ?? "dev-only-fallback-pepper-change-in-production";
        }

        private string OtpKey(OtpPurpose purpose, string email) => $"auth:otp:{purpose.ToString().ToLowerInvariant()}:{ComputeHmac(email)}";

        public async Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            var key = OtpKey(purpose, email);
            var existing = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
            var nowUtc = DateTime.UtcNow;

            if (existing != null && (nowUtc - existing.CreatedAtUtc).TotalSeconds < 60) throw new AppException(ErrorCode.OtpRateLimitExceeded);

            var otpCode = RandomNumberGenerator.GetInt32(100000, 1_000_000).ToString("D6");

            //lưu bản băm HMAC-SHA256  hạn 5 phút
            var entry = new OtpCacheEntry(
                OtpHash: ComputeHmac($"{email}:{purpose}:{otpCode}"),
                FailedAttempts: 0,
                CreatedAtUtc: nowUtc,
                ExpiresAtUtc: nowUtc.AddMinutes(5)
                );

            await _cache.SetAsync(key, entry, TimeSpan.FromMinutes(5), cancellationToken);
            return otpCode;
        }

        private string ComputeHmac(string value)
        {
            var keyBytes = Encoding.UTF8.GetBytes(_pepper);
            var inputBytes = Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant());

            return Convert.ToHexString(HMACSHA256.HashData(keyBytes, inputBytes)).ToLowerInvariant();
        }

        public async Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        {
            var key = UserVersionKey(userId);
            var version = await _cache.GetAsync<long?>(key, cancellationToken);
            if (version.HasValue && version.Value > 0) return version.Value;

            await _cache.SetAsync(key, 1L, expiration: null, cancellationToken);
            return 1L;

        }

        public async Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
        {
            var key = OtpKey(purpose, email);
            var gate = GetLock(key);
            await gate.WaitAsync(cancellationToken);
            try
            {
                var entry = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
                var nowUtc = DateTime.UtcNow;

                if (entry == null || entry.ExpiresAtUtc <= nowUtc)
                {
                    return false;
                }

                var expectedHash = ComputeHmac($"{email}:{purpose}:{otpCode}");

                var isMatch = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(entry.OtpHash),
                    Encoding.UTF8.GetBytes(expectedHash));

                if (!isMatch)
                {
                    var nextAttempts = entry.FailedAttempts + 1;
                    if (nextAttempts >= MaxOtpAttempts)
                    {
                        await _cache.RemoveAsync(key, cancellationToken);
                    }
                    else
                    {
                        await _cache.SetAsync(key, entry with { FailedAttempts = nextAttempts }, entry.ExpiresAtUtc - nowUtc, cancellationToken);
                    }

                    return false;
                }

                await _cache.RemoveAsync(key, cancellationToken);
                return true;
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
        {
            var ttl = session.ExpiresAtUtc - DateTime.UtcNow;
            if (ttl <= TimeSpan.Zero)
            {
                ttl = TimeSpan.FromDays(7);
            }

            await _cache.SetAsync(SessionKey(session.SessionId), session, ttl, cancellationToken);

            var userSessionsKey = UserSessionsKey(session.UserId);
            var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken) ?? new List<string>();

            sessionIds.Remove(session.SessionId);
            sessionIds.Add(session.SessionId);

            while (sessionIds.Count > MaxConcurrentSessionsPerUser)
            {
                var oldestSid = sessionIds[0];
                sessionIds.RemoveAt(0);

                await _cache.RemoveAsync(SessionKey(oldestSid), cancellationToken);
            }

            await _cache.SetAsync(userSessionsKey, sessionIds, TimeSpan.FromDays(7), cancellationToken);

        }

        public async Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default)
        {
            var count = await _cache.GetAsync<int?>(LoginFailureKey(email), cancellationToken) ?? 0;
            return count < MaxLoginFailures;
        }

        public async Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default)
        {
            var key = LoginFailureKey(email);
            var count = (await _cache.GetAsync<int?>(key, cancellationToken) ?? 0) + 1;

            await _cache.SetAsync(key, count, TimeSpan.FromMinutes(15), cancellationToken);
        }

        public async Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
        await _cache.RemoveAsync(LoginFailureKey(email), cancellationToken);

        public async Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
        await _cache.GetAsync<AuthSessionData>(SessionKey(sessionId), cancellationToken);

        public async Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        {
            var current = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
            var next = current + 1;
            await _cache.SetAsync(UserVersionKey(userId), next, expiration: null, cancellationToken);
            return next;
        }

        public async Task<bool> ValidateRequestSessionAsync(
        string sessionId,
        string userId,
        long tokenAuthVersion,
        CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra sid còn tồn tại và chưa hết hạn trong Redis không
            var session = await GetSessionAsync(sessionId, cancellationToken);
            if (session == null || session.ExpiresAtUtc <= DateTime.UtcNow)
                return false;

            if (!string.Equals(session.UserId, userId, StringComparison.Ordinal))
                return false;

            // 2. Kiểm tra auth_version trong JWT có khớp với auth_version hiện tại của User không
            var currentUserVersion = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
            return session.AuthVersion == tokenAuthVersion && session.AuthVersion == currentUserVersion;
        }

        public async Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            await _cache.RemoveAsync(SessionKey(sessionId), cancellationToken);

            var userSessionsKey = UserSessionsKey(userId);
            var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
            if (sessionIds != null && sessionIds.Remove(sessionId))
            {
                await _cache.SetAsync(userSessionsKey, sessionIds, TimeSpan.FromDays(7), cancellationToken);
            }
        }

        public async Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            // Tăng auth_version lên 1 -> Vô hiệu hóa mọi JWT của user này 
            await IncrementUserAuthVersionAsync(userId, cancellationToken);

            var userSessionsKey = UserSessionsKey(userId);
            var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
            if (sessionIds != null)
            {
                foreach (var sid in sessionIds)
                {
                    await _cache.RemoveAsync(SessionKey(sid), cancellationToken);
                }
                await _cache.RemoveAsync(userSessionsKey, cancellationToken);
            }
        }

        public async Task<long> RevokeOtherUserSessionsAsync(string userId, string currentSessionId, CancellationToken cancellationToken = default)
        {
            // Tăng auth_version lên 1 -> Vô hiệu hóa ngay lập tức mọi JWT Access Token cũ của user này
            var nextVersion = await IncrementUserAuthVersionAsync(userId, cancellationToken);

            var userSessionsKey = UserSessionsKey(userId);
            var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
            if (sessionIds != null)
            {
                foreach (var sid in sessionIds)
                {
                    if (!string.Equals(sid, currentSessionId, StringComparison.Ordinal))
                    {
                        await _cache.RemoveAsync(SessionKey(sid), cancellationToken);
                    }
                }
                await _cache.SetAsync(userSessionsKey, new List<string> { currentSessionId }, TimeSpan.FromDays(7), cancellationToken);
            }

            // Cập nhật session hiện tại với AuthVersion mới
            var currentSession = await GetSessionAsync(currentSessionId, cancellationToken);
            if (currentSession != null)
            {
                var updated = currentSession with { AuthVersion = nextVersion };
                var ttl = currentSession.ExpiresAtUtc - DateTime.UtcNow;
                if (ttl <= TimeSpan.Zero) ttl = TimeSpan.FromDays(7);
                await _cache.SetAsync(SessionKey(currentSessionId), updated, ttl, cancellationToken);
            }

            return nextVersion;
        }

        public async Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            var lockKey = SessionKey(sessionId);
            var gate = GetLock(lockKey);
            await gate.WaitAsync(cancellationToken);
            try
            {
                var session = await GetSessionAsync(sessionId, cancellationToken);
                if (session == null || session.ExpiresAtUtc <= nowUtc) return false;

                var oldBytes = Encoding.UTF8.GetBytes(session.RefreshTokenHash);
                var incomingBytes = Encoding.UTF8.GetBytes(expectedOldHash);

                if (oldBytes.Length != incomingBytes.Length || !CryptographicOperations.FixedTimeEquals(oldBytes, incomingBytes))
                    return false;

                var updatedSession = session with
                {
                    PreviousRefreshTokenHash = session.RefreshTokenHash,
                    RefreshTokenHash = newHash,
                    LastRotatedAtUtc = nowUtc,
                };

                await _cache.SetAsync(lockKey, updatedSession, session.ExpiresAtUtc - nowUtc, cancellationToken);
                return true;
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task<int> PurgeExpiredUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            var userSessionsKey = UserSessionsKey(userId);
            var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
            if (sessionIds == null || sessionIds.Count == 0) return 0;

            var validSessionIds = new List<string>();
            var purgedCount = 0;
            var now = DateTime.UtcNow;

            foreach (var sid in sessionIds)
            {
                var session = await GetSessionAsync(sid, cancellationToken);
                if (session == null || session.ExpiresAtUtc <= now)
                {
                    purgedCount++;
                    await _cache.RemoveAsync(SessionKey(sid), cancellationToken);
                }
                else
                {
                    validSessionIds.Add(sid);
                }
            }

            if (purgedCount > 0)
            {
                if (validSessionIds.Count > 0)
                {
                    await _cache.SetAsync(userSessionsKey, validSessionIds, TimeSpan.FromDays(7), cancellationToken);
                }
                else
                {
                    await _cache.RemoveAsync(userSessionsKey, cancellationToken);
                }
            }

            return purgedCount;
        }
    }
}
