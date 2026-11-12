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
using System.Diagnostics;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class DatabaseRestoreWorker(
    IServiceScopeFactory scopes,
    IOptions<RestoreOption> options,
    ILogger<DatabaseRestoreWorker> logger, ISystemAudit? audit = null) : BackgroundService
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
                if (audit is not null) await audit.WriteAsync(AuditLog.Create("JOB_FAILED", "Vòng xử lý khôi phục gặp lỗi.", new { job = nameof(DatabaseRestoreWorker) }, level: SystemLogLevel.Error, exception: ex, metadata: new(Source: nameof(DatabaseRestoreWorker))));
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
        using var auditScope = AuditLog.Begin(new(Source: nameof(DatabaseRestoreWorker)));
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var engine = scope.ServiceProvider.GetRequiredService<IDatabaseRestoreEngine>();
        var now = DateTime.UtcNow;

        // A restore is never retried into a potentially half-imported database.
        // Allow five minutes beyond the engine timeout for process/DB cleanup.
        var abandonedBefore = now.AddMinutes(-options.Value.TimeoutMinutes - 5);
        var abandonedCount = await db.RestoreHistories
            .Where(x => x.Status == RestoreHistoryStatus.Running &&
                (x.StartedAtUtc == null || x.StartedAtUtc <= abandonedBefore))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RestoreHistoryStatus.Failed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                .SetProperty(x => x.ErrorMessage,
                    "Restore execution was interrupted or expired. Submit a new request."),
                cancellationToken);

        if (abandonedCount > 0 && audit is not null)
            await audit.WriteAsync(AuditLog.Create("RESTORE_RECOVERY_FAILED", "Đánh dấu thất bại cho tác vụ khôi phục đã hết hạn xử lý.", new { affectedRecords = abandonedCount, errorCode = "EXECUTION_EXPIRED" }, level: SystemLogLevel.Error));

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

        var request = await db.RestoreHistories.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.RequestedByUserId, row.BackupId }).SingleAsync(cancellationToken);
        var watch = Stopwatch.StartNew();
        await OperationAudit.RecordAsync(audit, "RESTORE", "STARTED", id, request.RequestedByUserId, backupId: request.BackupId);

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

            if (restore.Reason?.Contains("[APPLY_TO_PRIMARY]") == true)
            {
                await PromoteToPrimaryAsync(db, restore.TargetDatabase, logger, cancellationToken);
            }

            var completedAt = DateTime.UtcNow;
            var updated = await Running(db, id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RestoreHistoryStatus.Completed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)completedAt)
                .SetProperty(x => x.ErrorMessage, (string?)null), cancellationToken);

            if (updated == 0)
            {
                await OperationAudit.RecordAsync(audit, "RESTORE", "LEASE_LOST", id, request.RequestedByUserId, watch.ElapsedMilliseconds, backupId: request.BackupId);
                logger.LogWarning("Restore {Id} finished after its execution expired.", id);
            }
            else await OperationAudit.RecordAsync(audit, "RESTORE", "COMPLETED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, backupId: request.BackupId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host's cancellation token cannot persist the terminal state.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                var failed = await FailAsync(db, id, "Restore was interrupted. Submit a new request.",
                    cleanup.Token);
                if (failed == 1) await OperationAudit.RecordAsync(audit, "RESTORE", "INTERRUPTED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, backupId: request.BackupId);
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
            var failed = await FailAsync(db, id, message, cancellationToken);
            if (failed == 1) await OperationAudit.RecordAsync(audit, "RESTORE", "FAILED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, backupId: request.BackupId, exception: ex);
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

    private static async Task PromoteToPrimaryAsync(CampusJobDbContext db, string sourceDb, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var connection = db.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            var tables = new List<string>();
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = $"SELECT table_name FROM information_schema.tables WHERE table_schema = '{sourceDb}' AND table_type = 'BASE TABLE';";
                await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    tables.Add(reader.GetString(0));
                }
            }

            if (tables.Count == 0) return;

            var excludedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "restore_history",
                "backup_records",
                "system_logs",
                "__efmigrationshistory"
            };

            var targetTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var targetCmd = connection.CreateCommand())
            {
                targetCmd.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'campusjob' AND table_type = 'BASE TABLE';";
                await using var reader = await targetCmd.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    targetTables.Add(reader.GetString(0));
                }
            }

            // Ensure current ADMIN accounts in primary DB are preserved in sourceDb before promoting,
            // so restoring an older snapshot never locks out the currently logged-in administrator.
            var prepSb = new System.Text.StringBuilder();
            prepSb.AppendLine("SET FOREIGN_KEY_CHECKS = 0;");
            if (tables.Contains("roles", StringComparer.OrdinalIgnoreCase) && targetTables.Contains("roles"))
            {
                prepSb.AppendLine($"INSERT IGNORE INTO `{sourceDb}`.`roles` SELECT * FROM `campusjob`.`roles`;");
            }
            if (tables.Contains("users", StringComparer.OrdinalIgnoreCase) && targetTables.Contains("users") && targetTables.Contains("roles"))
            {
                prepSb.AppendLine(
                    $"INSERT IGNORE INTO `{sourceDb}`.`users` SELECT u.* FROM `campusjob`.`users` u " +
                    "INNER JOIN `campusjob`.`roles` r ON u.`role_id` = r.`id` WHERE UPPER(r.`name`) = 'ADMIN';");
            }

            foreach (var table in tables)
            {
                if (excludedTables.Contains(table) || targetTables.Contains(table))
                    continue;

                prepSb.AppendLine($"CREATE TABLE IF NOT EXISTS `campusjob`.`{table}` LIKE `{sourceDb}`.`{table}`;");
            }
            prepSb.AppendLine("SET FOREIGN_KEY_CHECKS = 1;");
            await db.Database.ExecuteSqlRawAsync(prepSb.ToString(), cancellationToken);

            // Perform data replacement using pure DML inside a transaction so InnoDB MVCC keeps
            // `users` and `roles` continuously readable without any empty-table window.
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("SET FOREIGN_KEY_CHECKS = 0;");
            sb.AppendLine("START TRANSACTION;");
            foreach (var table in tables)
            {
                if (excludedTables.Contains(table))
                    continue;

                sb.AppendLine($"DELETE FROM `campusjob`.`{table}`;");
                sb.AppendLine($"INSERT INTO `campusjob`.`{table}` SELECT * FROM `{sourceDb}`.`{table}`;");
            }
            sb.AppendLine("COMMIT;");
            sb.AppendLine("SET FOREIGN_KEY_CHECKS = 1;");

            await db.Database.ExecuteSqlRawAsync(sb.ToString(), cancellationToken);
            logger.LogInformation("Successfully promoted restored database {SourceDb} to primary campusjob.", sourceDb);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to promote {SourceDb} to primary database.", sourceDb);
            throw;
        }
    }
}
