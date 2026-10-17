using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;
namespace CampusJob.Infrastructure.Security
{
    public class RedisAuthSessionService : IAuthSessionService
    {
        private readonly ICacheService _cache;
        private readonly string _pepper;

        private const int MaxOtpAttempts = 5;
        private static string UserVersionKey(string uid) => $"auth:user:{uid}:version";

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
            _pepper = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
        }

        private string OtpKey(OtpPurpose purpose, string email) => $"auth:otp:{purpose.ToString().ToLowerInvariant()}:{ComputeHmac(email)}";

        public async Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            var key = OtpKey(purpose, email);
            var existing = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
            var nowUtc = DateTime.UtcNow;

            if (existing != null && (nowUtc - existing.CreatedAtUtc).TotalSeconds < 60) throw new AppException(ErrorCode.OtpRateLimitExceeded);

            var otpCode = RandomNumberGenerator.GetInt32(100000, 999999).ToString("D6");

            //lưu bản băm HMAC-SHA256 với hạn 5 phút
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
    }
}
