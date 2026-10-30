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
        await ExecuteAsync(async () =>
        {
            var stored = await _database.StringSetAsync(Key(token, browserToken), JsonSerializer.Serialize(ticket), ttl, When.NotExists)
                .WaitAsync(cancellationToken);
            if (!stored) throw new AppException(ErrorCode.GoogleAuthUnavailable);
            return true;
        });
        return token;
    }

    public async Task<GoogleSignInTicket?> ReadAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Valid(ticket) || !Valid(browserToken)) return null;
        return await ExecuteAsync(async () =>
        {
            var value = await _database.StringGetAsync(Key(ticket, browserToken!)).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<GoogleSignInTicket>(value.ToString());
        });
    }

    public async Task<bool> ConsumeAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Valid(ticket) || !Valid(browserToken)) return false;
        return await ExecuteAsync(async () =>
        {
            var result = await _database.ScriptEvaluateAsync(ConsumeScript, [Key(ticket, browserToken!)])
                .WaitAsync(cancellationToken);
            return (long)result == 1;
        });
    }

    private string Key(string ticket, string browserToken) => $"{_prefix}auth:google:ticket:{Hash(ticket)}:{Hash(browserToken)}";
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool Valid(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (RedisException exception)
        {
            LogRedisFailure(exception);
            throw new AppException(ErrorCode.GoogleAuthUnavailable);
        }
        catch (TimeoutException exception)
        {
            LogRedisFailure(exception);
            throw new AppException(ErrorCode.GoogleAuthUnavailable);
        }
        catch (JsonException) { throw new AppException(ErrorCode.GoogleTicketInvalid); }
    }

    private void LogRedisFailure(Exception exception)
        => logger.LogWarning("Google sign-in Redis ticket operation failed ({ExceptionType}, connected={Connected}). Check Redis availability and configuration.",
            exception.GetType().Name, redis.IsConnected);
}
