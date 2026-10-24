using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class JobExpirationWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobExpirationWorker> _logger;
    public JobExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<JobExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("JobExpirationWorker started. Scan interval: {IntervalMinutes} minutes.", ScanInterval.TotalMinutes);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();
                var result = await handler.HandleAsync(stoppingToken);
                if (result.IsSuccess && result.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker transitioned {ExpiredCount} overdue OPEN job(s) to EXPIRED at {TimestampUtc}.",
                        result.Value,
                        DateTime.UtcNow);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while scanning and expiring overdue jobs.");
            }
            await Task.Delay(ScanInterval, stoppingToken);
        }
        _logger.LogInformation("JobExpirationWorker stopped.");
    }
}
