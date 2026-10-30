using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using StackExchange.Redis;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Integrations.Google
{
    public sealed class RedisGoogleLoginChallengeService(IConnectionMultiplexer redis, ILogger<RedisGoogleLoginChallengeService> logger) : IGoogleLoginChallengeService
    {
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

            try
            {
                RedisKey[] keys = [BuildKey(browserToken!)];
                RedisValue[] values = [nonce!];

                var result = await _database.ScriptEvaluateAsync(
                    ConsumeScript,
                    keys,
                    values)
                    .WaitAsync(cancellationToken);

                return (long)result == 1;
            }
            catch (RedisException exception)
            {
                LogRedisFailure("consume nonce", exception);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (TimeoutException exception)
            {
                LogRedisFailure("consume nonce", exception);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
        }

        public async Task<GoogleLoginChallenge> CreateAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nonce = CreateRandomValue();
            var browserToken = CreateRandomValue();
            var expiresAtUtc = DateTime.UtcNow.Add(Lifetime);
            try
            {
                var stored = await _database.StringSetAsync(
                    BuildKey(browserToken),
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
            catch (RedisException exception)
            {
                LogRedisFailure("create nonce", exception);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (TimeoutException exception)
            {
                LogRedisFailure("create nonce", exception);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
        }
        private void LogRedisFailure(string operation, Exception exception)
            => logger.LogWarning("Google sign-in Redis operation '{Operation}' failed ({ExceptionType}, connected={Connected}). Check Redis availability and configuration.",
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
