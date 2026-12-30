using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Offers.Commands.SendOfferReminder;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class OfferReminderWorker : BackgroundService
{
    public static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(60);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OfferReminderWorker> _logger;
    private readonly int _batchSize;
    private readonly ISystemAudit? _audit;

    public OfferReminderWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<OfferReminderWorker> logger,
        IOptions<OfferReminderOptions> options,
        ISystemAudit? audit = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _batchSize = options.Value.BatchSize;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OfferReminderWorker started; scan interval: {IntervalSeconds}s; batch size: {BatchSize}.",
            ScanInterval.TotalSeconds, _batchSize);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(ScanInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { _logger.LogInformation("OfferReminderWorker stopped."); }
    }

    // A scheduled maintenance entry point, not an HTTP endpoint.
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await AuditJob.RunAsync(_audit, nameof(OfferReminderWorker), async () =>
        {
            return await SendDueRemindersAsync(cancellationToken);
        }, cancellationToken, recordEmptyRuns: false);
    }

    private async Task<int?> SendDueRemindersAsync(CancellationToken cancellationToken)
    {
        var sent = 0;
        long after = 0;
        // Mốc nhắc chỉ kéo dài vài phút nên mỗi lượt quét hết mọi trang.
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            OfferReminderScanPage page;
            try
            {
                await using var scan = _scopeFactory.CreateAsyncScope();
                var handler = scan.ServiceProvider.GetRequiredService<GetOfferReminderCandidatesHandler>();
                page = (await handler.HandleAsync(new(_batchSize, after), cancellationToken)).Value;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                _logger.LogError(error, "Offer reminder scan failed; the next scheduled pass will retry.");
                return sent;
            }

            foreach (var candidate in page.Due)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var handler = scope.ServiceProvider.GetRequiredService<SendOfferReminderHandler>();
                    if ((await handler.HandleAsync(new(candidate.ApplicationId, candidate.JobSeekerId), cancellationToken)).Value) sent++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    _logger.LogError(error, "Offer reminder failed for application {ApplicationId}; later candidates will continue.", candidate.ApplicationId);
                }
            }
            after = page.NextAfterId;
        }
        while (after > 0);

        if (sent > 0) _logger.LogInformation("Offer reminder pass: sent {SentCount}.", sent);
        return sent;
    }
}
