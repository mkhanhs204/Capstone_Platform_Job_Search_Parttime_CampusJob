using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Queries.GetOfferExpirationCandidates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class OfferExpirationWorker(IServiceScopeFactory scopeFactory, ILogger<OfferExpirationWorker> logger,
    IOptions<OfferExpirationOptions> options) : BackgroundService
{
    public static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(60);
    private readonly int _batchSize = options.Value.BatchSize;
    private long _afterApplicationId;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("OfferExpirationWorker started. ProcessingImplemented: {ProcessingImplemented}; scan interval: {IntervalSeconds}s; batch size: {BatchSize}.",
            true, ScanInterval.TotalSeconds, _batchSize);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(ScanInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { logger.LogInformation("OfferExpirationWorker stopped."); }
    }

    // A scheduled maintenance entry point, not an HTTP endpoint.
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<OfferExpirationCandidateDto> candidates;
        try
        {
            await using var scan = scopeFactory.CreateAsyncScope();
            var handler = scan.ServiceProvider.GetRequiredService<GetOfferExpirationCandidatesHandler>();
            candidates = (await handler.HandleAsync(new(_batchSize, _afterApplicationId), cancellationToken)).Value;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogError(error, "Offer expiration scan failed; the next scheduled pass will retry.");
            return;
        }
        var expired = 0;
        var skipped = 0;
        var failed = 0;
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Discard tracked state and UoW after each candidate, including failed rollbacks.
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ExpireJobOfferHandler>();
                if ((await handler.HandleAsync(new(candidate.ApplicationId, candidate.JobSeekerId), cancellationToken)).Value) expired++;
                else skipped++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                failed++;
                logger.LogError(error, "Offer expiration failed for application {ApplicationId}; later candidates will continue.", candidate.ApplicationId);
            }
            _afterApplicationId = candidate.ApplicationId;
        }
        if (candidates.Count < _batchSize) _afterApplicationId = 0;
        logger.LogInformation("Offer expiration pass: scanned {ScannedCount}, expired {ExpiredCount}, skipped {SkippedCount}, failed {FailedCount}.",
            candidates.Count, expired, skipped, failed);
    }
}