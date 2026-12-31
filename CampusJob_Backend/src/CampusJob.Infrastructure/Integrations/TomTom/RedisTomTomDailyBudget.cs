using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Time;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CampusJob.Infrastructure.Integrations.TomTom;

public enum TomTomBudgetResult
{
    Allowed,
    LimitReached,
    Unavailable
}

public interface ITomTomDailyBudget
{
    Task<TomTomBudgetResult> TryConsumeAsync(CancellationToken cancellationToken);
}

/// <summary>Đếm lượt gọi TomTom theo ngày Việt Nam, dùng chung cho mọi tiến trình API.</summary>
public sealed class RedisTomTomDailyBudget(
    IConnectionMultiplexer redis,
    IOptions<TomTomSettings> settings,
    IConfiguration configuration,
    IClock clock,
    ILogger<RedisTomTomDailyBudget> logger) : ITomTomDailyBudget
{
    private const int ExpirySeconds = 172_800;

    private const string IncrementScript = """
        local n = redis.call('INCR', KEYS[1])
        if n == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end
        return n
        """;

    private readonly string _prefix = configuration["Redis:InstanceName"] ?? "cjs:dev:";

    public async Task<TomTomBudgetResult> TryConsumeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!redis.IsConnected)
        {
            logger.LogWarning("Không đếm được lượt gọi TomTom vì Redis chưa kết nối.");
            return TomTomBudgetResult.Unavailable;
        }

        var day = VietnamTimeHelper.ToVietnamTime(clock.UtcNow).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var key = $"{_prefix}tomtom:requests:{day}";

        try
        {
            var result = await redis.GetDatabase()
                .ScriptEvaluateAsync(IncrementScript, [key], [ExpirySeconds])
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            return (long)result > settings.Value.DailyRequestLimit
                ? TomTomBudgetResult.LimitReached
                : TomTomBudgetResult.Allowed;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning("Không đếm được lượt gọi TomTom ({ErrorType}).", ex.GetType().Name);
            return TomTomBudgetResult.Unavailable;
        }
    }
}
