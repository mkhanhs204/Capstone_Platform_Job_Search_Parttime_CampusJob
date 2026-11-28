using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CampusJob.Infrastructure.Integrations.Google;

public sealed class RedisGoogleSignInTicketStore(IConnectionMultiplexer redis, IConfiguration configuration, ILogger<RedisGoogleSignInTicketStore> logger)
    : IGoogleSignInTicketStore
{
    private static readonly ConcurrentDictionary<string, (GoogleSignInTicket Ticket, DateTime ExpiresAtUtc)> FallbackStore = new(StringComparer.Ordinal);
    private readonly IDatabase _database = redis.GetDatabase();
    private readonly string _prefix = configuration["Redis:InstanceName"] ?? "cjs:dev:";
    private const string ConsumeScript = """
        if redis.call('EXISTS', KEYS[1]) == 0 then return 0 end
        redis.call('DEL', KEYS[1])
        return 1
        """;

    public async Task<string> CreateAsync(GoogleSignInTicket ticket, string browserToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var ttl = ticket.ExpiresAtUtc - DateTime.UtcNow;
        if (!Valid(browserToken) || ttl <= TimeSpan.Zero || ttl > TimeSpan.FromMinutes(5))
            throw new AppException(ErrorCode.GoogleTicketInvalid);

        var key = Key(token, browserToken);
        if (redis.IsConnected)
        {
            try
            {
                var stored = await _database.StringSetAsync(key, JsonSerializer.Serialize(ticket), ttl, When.NotExists)
                    .WaitAsync(cancellationToken);
                if (!stored) throw new AppException(ErrorCode.GoogleAuthUnavailable);
                return token;
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                LogRedisFallback("create ticket", ex);
            }
        }

        PruneExpiredFallbackEntries();
        if (!FallbackStore.TryAdd(key, (ticket, ticket.ExpiresAtUtc)))
            throw new AppException(ErrorCode.GoogleAuthUnavailable);
        return token;
    }

    public async Task<GoogleSignInTicket?> ReadAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Valid(ticket) || !Valid(browserToken)) return null;

        var key = Key(ticket, browserToken!);
        if (redis.IsConnected)
        {
            try
            {
                var value = await _database.StringGetAsync(key).WaitAsync(cancellationToken);
                if (!value.IsNullOrEmpty)
                    return JsonSerializer.Deserialize<GoogleSignInTicket>(value.ToString());
            }
            catch (JsonException) { throw new AppException(ErrorCode.GoogleTicketInvalid); }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                LogRedisFallback("read ticket", ex);
            }
        }

        if (FallbackStore.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAtUtc > DateTime.UtcNow)
                return entry.Ticket;
            FallbackStore.TryRemove(key, out _);
        }

        return null;
    }

    public async Task<bool> ConsumeAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Valid(ticket) || !Valid(browserToken)) return false;

        var key = Key(ticket, browserToken!);
        if (redis.IsConnected)
        {
            try
            {
                var result = await _database.ScriptEvaluateAsync(ConsumeScript, [key])
                    .WaitAsync(cancellationToken);
                if ((long)result == 1)
                    return true;
            }
            catch (Exception ex) when (ex is RedisException or TimeoutException)
            {
                LogRedisFallback("consume ticket", ex);
            }
        }

        return FallbackStore.TryRemove(key, out var entry) && entry.ExpiresAtUtc > DateTime.UtcNow;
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

    private string Key(string ticket, string browserToken) => $"{_prefix}auth:google:ticket:{Hash(ticket)}:{Hash(browserToken)}";
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool Valid(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private void LogRedisFallback(string operation, Exception exception)
        => logger.LogWarning("Google sign-in Redis ticket '{Operation}' fell back to in-memory store ({ExceptionType}, connected={Connected}).",
            operation, exception.GetType().Name, redis.IsConnected);
}
