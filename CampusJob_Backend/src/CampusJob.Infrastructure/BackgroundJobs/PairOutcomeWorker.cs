using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.ShiftPairs;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Báo kết quả của cặp ca mỗi phút và kiểm tra trùng lịch mỗi ngày một lần sau 08:00 giờ Việt Nam.
/// Ngày đã kiểm tra giữ trong bộ nhớ; khởi động lại chạy lại cũng không gửi trùng nhờ khóa sự kiện.
/// </summary>
public class PairOutcomeWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<PairOutcomeWorker> logger,
    ISystemAudit? audit = null) : BackgroundService
{
    public static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan ConflictCheckFrom = TimeSpan.FromHours(8);
    private const int BatchSize = 100;
    private DateOnly? _conflictsCheckedOn;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PairOutcomeWorker started; scan interval: {IntervalSeconds}s.", ScanInterval.TotalSeconds);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(ScanInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { logger.LogInformation("PairOutcomeWorker stopped."); }
    }

    // A scheduled maintenance entry point, not an HTTP endpoint.
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await AuditJob.RunAsync(audit, nameof(PairOutcomeWorker), async () =>
        {
            return await ProcessAsync(cancellationToken);
        }, cancellationToken, recordEmptyRuns: false);
    }

    private async Task<int?> ProcessAsync(CancellationToken cancellationToken)
    {
        var (sent, _) = await ForEachPairAsync(
            (repository, after) => repository.GetPendingOutcomesAsync(BatchSize, after, cancellationToken),
            async (services, row) =>
                (await services.GetRequiredService<NotifyPairOutcomeHandler>().HandleAsync(row, cancellationToken)).Value,
            cancellationToken);

        DateTime local;
        await using (var scope = scopeFactory.CreateAsyncScope())
            local = VietnamTimeHelper.ToVietnamTime(scope.ServiceProvider.GetRequiredService<IClock>().UtcNow);
        var today = DateOnly.FromDateTime(local);

        if (local.TimeOfDay >= ConflictCheckFrom && _conflictsCheckedOn != today)
        {
            var (warned, complete) = await ForEachPairAsync(
                (repository, after) => repository.GetOpenPairsAsync(BatchSize, after, cancellationToken),
                async (services, row) =>
                    (await services.GetRequiredService<CheckPairScheduleConflictHandler>().HandleAsync(row, cancellationToken)).Value ? 1 : 0,
                cancellationToken);
            sent += warned;
            // Quét hỏng giữa chừng thì lượt sau quét lại; khóa sự kiện giữ cho không gửi trùng.
            if (complete) _conflictsCheckedOn = today;
        }

        if (sent > 0) logger.LogInformation("Shift pair pass: sent {SentCount}.", sent);
        return sent;
    }

    private async Task<(int Sent, bool Complete)> ForEachPairAsync(
        Func<IShiftPairRepository, long, Task<IReadOnlyList<ShiftPairScanRow>>> page,
        Func<IServiceProvider, ShiftPairScanRow, Task<int>> handle,
        CancellationToken cancellationToken)
    {
        var sent = 0;
        long after = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ShiftPairScanRow> rows;
            try
            {
                await using var scan = scopeFactory.CreateAsyncScope();
                rows = await page(scan.ServiceProvider.GetRequiredService<IShiftPairRepository>(), after);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                logger.LogError(error, "Shift pair scan failed; the next scheduled pass will retry.");
                return (sent, false);
            }

            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    sent += await handle(scope.ServiceProvider, row);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    logger.LogError(error, "Shift pair {PairId} failed; later pairs will continue.", row.PairId);
                }
            }

            if (rows.Count < BatchSize) return (sent, true);
            after = rows[^1].PairId;
        }
    }
}
