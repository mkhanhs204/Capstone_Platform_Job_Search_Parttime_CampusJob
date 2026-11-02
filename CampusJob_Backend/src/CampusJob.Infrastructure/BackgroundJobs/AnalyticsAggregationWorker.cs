using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Analytics.Commands.RebuildDailyAnalytics;
using CampusJob.Application.Features.Analytics.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class AnalyticsAggregationWorker(IServiceScopeFactory scopeFactory, IClock clock,
    ILogger<AnalyticsAggregationWorker> logger, ISystemAudit? audit = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            var failed = false;
            try
            {
                await AuditJob.RunAsync(audit, "AnalyticsAggregation.RebuildSnapshots", async () =>
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    return await scope.ServiceProvider.GetRequiredService<RebuildDailyAnalyticsHandler>().RefreshHistoricalAsync(stoppingToken);
                }, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                if (stoppingToken.IsCancellationRequested) break;
                failed = true;
                try { logger.LogError(exception, "Daily snapshot aggregation failed; missing days will be retried."); }
                catch (Exception) { /* Ignore logger disposal during shutdown */ }
            }
            try
            {
                await AuditJob.RunAsync(audit, "AnalyticsAggregation.RefreshActivity", async () =>
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IAnalyticsAggregator>().RefreshHistoricalAsync(stoppingToken);
                    return null;
                }, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                if (stoppingToken.IsCancellationRequested) break;
                failed = true;
                try { logger.LogError(exception, "Historical analytics aggregation failed; uncached requests will query the database."); }
                catch (Exception) { /* Ignore logger disposal during shutdown */ }
            }
            var now = clock.UtcNow;
            var delay = GetNextRunUtc(now) - now;
            if (failed && delay > TimeSpan.FromMinutes(5)) delay = TimeSpan.FromMinutes(5);
            try { await Task.Delay(delay, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public static DateTime GetNextRunUtc(DateTime nowUtc)
    {
        var today = VietnamAnalyticsCalendar.GetDate(nowUtc);
        var next = VietnamAnalyticsCalendar.StartUtc(today).AddMinutes(5);
        return next > nowUtc ? next : next.AddDays(1);
    }
}
