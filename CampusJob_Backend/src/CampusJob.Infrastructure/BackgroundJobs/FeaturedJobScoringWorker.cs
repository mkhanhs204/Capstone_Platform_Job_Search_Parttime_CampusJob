using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class FeaturedJobScoringWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<FeaturedJobScoringWorker> logger,
    IOptions<FeaturedJobScoringOptions> options) : BackgroundService
{
    private readonly FeaturedJobScoringOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("FeaturedJobScoringWorker is disabled.");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
        logger.LogInformation(
            "FeaturedJobScoringWorker started. Interval: {IntervalMinutes} minutes.",
            interval.TotalMinutes);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            logger.LogInformation("FeaturedJobScoringWorker stopped.");
        }
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<RecalculateFeaturedScoresHandler>();
            var result = await handler.HandleAsync(cancellationToken);
            if (result.IsSuccess)
            {
                logger.LogInformation(
                    "FeaturedJobScoringWorker recalculated {Count} job score(s).",
                    result.Value);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            logger.LogError(error, "FeaturedJobScoringWorker pass failed; will retry next interval.");
        }
    }
}
