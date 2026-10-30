using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Restore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class DatabaseRestoreWorker(
    IServiceScopeFactory scopes,
    IOptions<RestoreOption> options,
    ILogger<DatabaseRestoreWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Database restore worker is disabled.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessOneAsync(stoppingToken))
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Restore worker iteration failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task<bool> ProcessOneAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var engine = scope.ServiceProvider.GetRequiredService<IDatabaseRestoreEngine>();
        var now = DateTime.UtcNow;

        // A restore is never retried into a potentially half-imported database.
        // Allow five minutes beyond the engine timeout for process/DB cleanup.
        var abandonedBefore = now.AddMinutes(-options.Value.TimeoutMinutes - 5);
        await db.RestoreHistories
            .Where(x => x.Status == RestoreHistoryStatus.Running &&
                (x.StartedAtUtc == null || x.StartedAtUtc <= abandonedBefore))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RestoreHistoryStatus.Failed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                .SetProperty(x => x.ErrorMessage,
                    "Restore execution was interrupted or expired. Submit a new request."),
                cancellationToken);

        var id = await db.RestoreHistories.AsNoTracking()
            .Where(x => x.Status == RestoreHistoryStatus.Queued)
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (id == 0)
            return false;

        now = DateTime.UtcNow;
        var claimed = await db.RestoreHistories
            .Where(x => x.Id == id && x.Status == RestoreHistoryStatus.Queued)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RestoreHistoryStatus.Running)
                .SetProperty(x => x.StartedAtUtc, (DateTime?)now)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)null)
                .SetProperty(x => x.ErrorMessage, (string?)null), cancellationToken);

        if (claimed != 1)
            return false;

        try
        {
            var restore = await db.RestoreHistories.AsNoTracking()
                .Include(x => x.Backup)
                .SingleAsync(x => x.Id == id, cancellationToken);
            var backup = restore.Backup;

            if (backup.Status != BackupRecordStatus.Completed ||
                backup.SizeBytes is null or <= 0 ||
                string.IsNullOrWhiteSpace(backup.StorageKey) ||
                string.IsNullOrWhiteSpace(backup.Sha256) ||
                string.IsNullOrWhiteSpace(restore.TargetDatabase))
            {
                throw new InvalidDataException("Backup is no longer restorable.");
            }

            await engine.RestoreAsync(new BackupArtifact(
                    backup.StorageKey, backup.SizeBytes.Value, backup.Sha256),
                restore.TargetDatabase, cancellationToken);

            var completedAt = DateTime.UtcNow;
            var updated = await Running(db, id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RestoreHistoryStatus.Completed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)completedAt)
                .SetProperty(x => x.ErrorMessage, (string?)null), cancellationToken);

            if (updated == 0)
                logger.LogWarning("Restore {Id} finished after its execution expired.", id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host's cancellation token cannot persist the terminal state.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await FailAsync(db, id, "Restore was interrupted. Submit a new request.",
                    cleanup.Token);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not mark interrupted restore {Id} as failed.", id);
            }
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not restore backup for request {Id}.", id);
            var message = ex switch
            {
                TimeoutException => "Restore timed out. Submit a new request.",
                InvalidDataException or FileNotFoundException =>
                    "Backup artifact is missing or invalid. Check server logs.",
                _ => "Database restore failed. Check server logs."
            };
            await FailAsync(db, id, message, cancellationToken);
        }

        return true;
    }

    private static IQueryable<RestoreHistory> Running(CampusJobDbContext db, long id) =>
        db.RestoreHistories.Where(x => x.Id == id && x.Status == RestoreHistoryStatus.Running);

    private static Task<int> FailAsync(CampusJobDbContext db, long id,
        string message, CancellationToken cancellationToken)
    {
        var completedAt = DateTime.UtcNow;
        return Running(db, id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, RestoreHistoryStatus.Failed)
            .SetProperty(x => x.CompletedAtUtc, (DateTime?)completedAt)
            .SetProperty(x => x.ErrorMessage, message), cancellationToken);
    }
}
