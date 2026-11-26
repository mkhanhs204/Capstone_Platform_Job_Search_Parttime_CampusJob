using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CampusJob.Infrastructure.Integrations.Google
{
    public sealed class RedisGoogleLoginChallengeService(IConnectionMultiplexer redis, ILogger<RedisGoogleLoginChallengeService> logger) : IGoogleLoginChallengeService
    {
        private static readonly ConcurrentDictionary<string, (string Nonce, DateTime ExpiresAtUtc)> FallbackStore = new(StringComparer.Ordinal);
        private readonly IDatabase _database = redis.GetDatabase();

        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
        private const string ConsumeScript = """
        local expected = redis.call('GET', KEYS[1])

        if not expected or expected ~= ARGV[1] then
            return 0
        end

        redis.call('DEL', KEYS[1])
        return 1
        """;

        public async Task<bool> ConsumeAsync(
            string? browserToken,
            string? nonce,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!IsChallengeValue(browserToken) || !IsChallengeValue(nonce))
                return false;

            var key = BuildKey(browserToken!);
            if (redis.IsConnected)
            {
                try
                {
                    RedisKey[] keys = [key];
                    RedisValue[] values = [nonce!];

                    var result = await _database.ScriptEvaluateAsync(
                        ConsumeScript,
                        keys,
                        values)
                        .WaitAsync(cancellationToken);

                    if ((long)result == 1)
                        return true;
                }
                catch (Exception exception) when (exception is RedisException or TimeoutException)
                {
                    LogRedisFallback("consume nonce", exception);
                }
            }

            if (FallbackStore.TryGetValue(key, out var entry)
                && entry.ExpiresAtUtc > DateTime.UtcNow
                && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(entry.Nonce), Encoding.UTF8.GetBytes(nonce!)))
            {
                return FallbackStore.TryRemove(key, out _);
            }

            return false;
        }

        public async Task<GoogleLoginChallenge> CreateAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nonce = CreateRandomValue();
            var browserToken = CreateRandomValue();
            var expiresAtUtc = DateTime.UtcNow.Add(Lifetime);
            var key = BuildKey(browserToken);

            if (redis.IsConnected)
            {
                try
                {
                    var stored = await _database.StringSetAsync(
                        key,
                        nonce,
                        Lifetime,
                        When.NotExists)
                        .WaitAsync(cancellationToken);

                    if (!stored)
                        throw new AppException(ErrorCode.GoogleAuthUnavailable);

                    return new GoogleLoginChallenge(
                        Nonce: nonce,
                        BrowserToken: browserToken,
                        ExpiresAtUtc: expiresAtUtc);
                }
                catch (Exception exception) when (exception is RedisException or TimeoutException)
                {
                    LogRedisFallback("create nonce", exception);
                }
            }

            PruneExpiredFallbackEntries();
            if (!FallbackStore.TryAdd(key, (nonce, expiresAtUtc)))
                throw new AppException(ErrorCode.GoogleAuthUnavailable);

            return new GoogleLoginChallenge(
                Nonce: nonce,
                BrowserToken: browserToken,
                ExpiresAtUtc: expiresAtUtc);
        }

        private static void PruneExpiredFallbackEntries()
        {
            if (FallbackStore.Count < 64) return;
            var now = DateTime.UtcNow;
            foreach (var kv in FallbackStore)
            {
                if (kv.Value.ExpiresAtUtc <= now)
                    FallbackStore.TryRemove(kv.Key, out _);
            }
        }

        private void LogRedisFallback(string operation, Exception exception)
            => logger.LogWarning("Google sign-in Redis challenge '{Operation}' fell back to in-memory store ({ExceptionType}, connected={Connected}).",
                operation, exception.GetType().Name, redis.IsConnected);

        private static string CreateRandomValue()
            => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        private static bool IsChallengeValue(string? value)
            => value is { Length: 64 } && value.All(Uri.IsHexDigit);

        private static string BuildKey(string browserToken)
        {
            var hash = SHA256.HashData(
                Encoding.UTF8.GetBytes(browserToken));

            return $"auth:google:challenge:{Convert.ToHexString(hash)}";
        }
    }
}
