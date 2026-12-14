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
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.RegularExpressions;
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
                MySqlRestoreException or MissingMigrationHistoryException => ex.Message,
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

    private static readonly Regex SafeIdentifierPattern = new(@"\A[A-Za-z0-9_]{1,64}\z", RegexOptions.Compiled);

    private static readonly HashSet<string> ExcludedPromotionTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "restore_history",
        "backup_records",
        "system_logs",
        "__efmigrationshistory"
    };

    private sealed record ColumnMetadata(
        string Name,
        bool IsNullable,
        bool HasDefault,
        bool IsAutoIncrement,
        bool IsGenerated);

    private sealed record TableSchema(
        string ExactName,
        List<ColumnMetadata> Columns);

    private sealed class MissingMigrationHistoryException() : InvalidOperationException(
        "Không thể áp dụng vào database chính vì bản sao lưu thiếu bảng __EFMigrationsHistory. Hãy khôi phục vào database kiểm tra độc lập.");

    internal static async Task PromoteToPrimaryAsync(CampusJobDbContext db, string sourceDb, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var connection = db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            var primaryDb = string.IsNullOrWhiteSpace(connection.Database) ? "campusjob" : connection.Database;
            ValidateIdentifier(sourceDb, nameof(sourceDb));
            ValidateIdentifier(primaryDb, nameof(primaryDb));

            var sourceSchemas = await LoadTableSchemasAsync(connection, sourceDb, cancellationToken);
            // Keep the pre-existing EF history requirement for writes to the primary database.
            if (!sourceSchemas.ContainsKey("__EFMigrationsHistory"))
                throw new MissingMigrationHistoryException();

            var targetSchemas = await LoadTableSchemasAsync(connection, primaryDb, cancellationToken);
            if (targetSchemas.Count == 0)
                throw new InvalidDataException($"Primary database '{primaryDb}' has no tables to promote into.");

            // Never use CREATE TABLE ... LIKE from sourceDb: MySQL drops FOREIGN KEY constraints on LIKE
            // and doing so would also resurrect legacy tables dropped by newer migrations.
            foreach (var sourceTable in sourceSchemas.Keys)
            {
                if (!ExcludedPromotionTables.Contains(sourceTable) && !targetSchemas.ContainsKey(sourceTable))
                {
                    logger.LogWarning(
                        "Skipping table {Table} from backup {SourceDb} because it does not exist in primary database {PrimaryDb}.",
                        sourceTable, sourceDb, primaryDb);
                }
            }

            // Build deterministic column-intersection copy plans and validate schema compatibility
            // BEFORE modifying any data in primaryDb.
            var copyPlans = new Dictionary<string, (string SourceTable, string TargetColsSql, string SourceColsSql)>(StringComparer.OrdinalIgnoreCase);
            foreach (var (targetKey, targetSchema) in targetSchemas)
            {
                if (ExcludedPromotionTables.Contains(targetKey))
                    continue;

                if (!sourceSchemas.TryGetValue(targetKey, out var sourceSchema))
                    continue;

                var (commonPairs, missingRequired) = MatchColumns(sourceSchema.Columns, targetSchema.Columns);
                var sourceHasRows = await TableHasRowsAsync(connection, sourceDb, sourceSchema.ExactName, cancellationToken);

                if (sourceHasRows && missingRequired.Count > 0)
                {
                    throw new InvalidDataException(
                        $"Cannot promote table '{targetSchema.ExactName}' from '{sourceDb}' into '{primaryDb}' " +
                        $"because required column(s) [{string.Join(", ", missingRequired)}] are missing in the backup.");
                }

                if (sourceHasRows && commonPairs.Count == 0)
                {
                    throw new InvalidDataException(
                        $"Cannot promote table '{targetSchema.ExactName}' from '{sourceDb}' into '{primaryDb}' " +
                        "because there are no matching columns between the backup and the current schema.");
                }

                if (commonPairs.Count > 0)
                {
                    var targetColsSql = string.Join(", ", commonPairs.Select(p => QuoteIdentifier(p.TargetColumn)));
                    var sourceColsSql = string.Join(", ", commonPairs.Select(p => QuoteIdentifier(p.SourceColumn)));
                    copyPlans[targetKey] = (sourceSchema.ExactName, targetColsSql, sourceColsSql);
                }
            }

            var foreignKeyChecksDisabled = false;
            try
            {
                await ExecuteNonQueryAsync(connection, null, "SET FOREIGN_KEY_CHECKS = 0;", cancellationToken);
                foreignKeyChecksDisabled = true;

                // Ensure current ADMIN accounts in primary DB are preserved in sourceDb before promoting,
                // so restoring an older snapshot never locks out the currently logged-in administrator.
                if (sourceSchemas.TryGetValue("roles", out var sourceRoles) &&
                    targetSchemas.TryGetValue("roles", out var targetRoles))
                {
                    var (roleCols, missingRoleCols) = MatchColumns(targetRoles.Columns, sourceRoles.Columns);
                    if (roleCols.Count > 0 && missingRoleCols.Count == 0)
                    {
                        var dstCols = string.Join(", ", roleCols.Select(p => QuoteIdentifier(p.TargetColumn)));
                        var srcCols = string.Join(", ", roleCols.Select(p => QuoteIdentifier(p.SourceColumn)));
                        await ExecuteNonQueryAsync(
                            connection,
                            null,
                            $"INSERT IGNORE INTO {QuoteTable(sourceDb, sourceRoles.ExactName)} ({dstCols}) " +
                            $"SELECT {srcCols} FROM {QuoteTable(primaryDb, targetRoles.ExactName)};",
                            cancellationToken);
                    }
                }

                if (sourceSchemas.TryGetValue("users", out var sourceUsers) &&
                    targetSchemas.TryGetValue("users", out var targetUsers) &&
                    targetSchemas.TryGetValue("roles", out var primaryRoles))
                {
                    var (userCols, missingUserCols) = MatchColumns(targetUsers.Columns, sourceUsers.Columns);
                    if (userCols.Count > 0 && missingUserCols.Count == 0)
                    {
                        var dstCols = string.Join(", ", userCols.Select(p => QuoteIdentifier(p.TargetColumn)));
                        var srcCols = string.Join(", ", userCols.Select(p => $"u.{QuoteIdentifier(p.SourceColumn)}"));
                        await ExecuteNonQueryAsync(
                            connection,
                            null,
                            $"INSERT IGNORE INTO {QuoteTable(sourceDb, sourceUsers.ExactName)} ({dstCols}) " +
                            $"SELECT {srcCols} FROM {QuoteTable(primaryDb, targetUsers.ExactName)} u " +
                            $"INNER JOIN {QuoteTable(primaryDb, primaryRoles.ExactName)} r ON u.`role_id` = r.`id` " +
                            "WHERE UPPER(r.`name`) = 'ADMIN';",
                            cancellationToken);
                    }
                }

                // Perform data replacement using pure DML inside a single transaction so InnoDB MVCC keeps
                // `users` and `roles` continuously readable, preserves all FOREIGN KEY constraints on primaryDb,
                // and also clears newer tables that did not yet exist in older snapshots.
                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                foreach (var (targetKey, targetSchema) in targetSchemas)
                {
                    if (ExcludedPromotionTables.Contains(targetKey))
                        continue;

                    await ExecuteNonQueryAsync(
                        connection,
                        transaction,
                        $"DELETE FROM {QuoteTable(primaryDb, targetSchema.ExactName)};",
                        cancellationToken);

                    if (copyPlans.TryGetValue(targetKey, out var plan))
                    {
                        await ExecuteNonQueryAsync(
                            connection,
                            transaction,
                            $"INSERT INTO {QuoteTable(primaryDb, targetSchema.ExactName)} ({plan.TargetColsSql}) " +
                            $"SELECT {plan.SourceColsSql} FROM {QuoteTable(sourceDb, plan.SourceTable)};",
                            cancellationToken);
                    }
                }

                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("Successfully promoted restored database {SourceDb} to primary {PrimaryDb}.", sourceDb, primaryDb);
            }
            finally
            {
                if (foreignKeyChecksDisabled && connection.State == ConnectionState.Open)
                {
                    try
                    {
                        await ExecuteNonQueryAsync(connection, null, "SET FOREIGN_KEY_CHECKS = 1;", CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Could not re-enable FOREIGN_KEY_CHECKS after promotion of {SourceDb}.", sourceDb);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to promote {SourceDb} to primary database.", sourceDb);
            throw;
        }
    }

    private static async Task<Dictionary<string, TableSchema>> LoadTableSchemasAsync(
        DbConnection connection,
        string schemaName,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, TableSchema>(StringComparer.OrdinalIgnoreCase);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT c.table_name, c.column_name, c.is_nullable, c.column_default, c.extra
            FROM information_schema.columns c
            INNER JOIN information_schema.tables t
                ON t.table_schema = c.table_schema AND t.table_name = c.table_name
            WHERE c.table_schema = @schema
              AND t.table_type = 'BASE TABLE'
            ORDER BY c.table_name, c.ordinal_position;
            """;
        var param = cmd.CreateParameter();
        param.ParameterName = "@schema";
        param.Value = schemaName;
        cmd.Parameters.Add(param);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var tableName = reader.GetString(0);
            var columnName = reader.GetString(1);
            var isNullable = string.Equals(reader.GetString(2), "YES", StringComparison.OrdinalIgnoreCase);
            var hasDefault = !reader.IsDBNull(3);
            var extra = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
            var isAutoIncrement = extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase);
            var isGenerated = extra.Contains("GENERATED", StringComparison.OrdinalIgnoreCase);

            if (!result.TryGetValue(tableName, out var schema))
            {
                schema = new TableSchema(tableName, []);
                result[tableName] = schema;
            }

            schema.Columns.Add(new ColumnMetadata(columnName, isNullable, hasDefault, isAutoIncrement, isGenerated));
        }

        return result;
    }

    private static (List<(string SourceColumn, string TargetColumn)> CommonPairs, List<string> MissingRequiredColumns)
        MatchColumns(List<ColumnMetadata> sourceColumns, List<ColumnMetadata> targetColumns)
    {
        var sourceByName = sourceColumns
            .ToDictionary(c => c.Name, c => c, StringComparer.OrdinalIgnoreCase);

        var commonPairs = new List<(string SourceColumn, string TargetColumn)>();
        var missingRequired = new List<string>();

        foreach (var targetCol in targetColumns)
        {
            if (targetCol.IsGenerated)
                continue;

            if (sourceByName.TryGetValue(targetCol.Name, out var sourceCol))
            {
                commonPairs.Add((sourceCol.Name, targetCol.Name));
            }
            else if (!targetCol.IsNullable && !targetCol.HasDefault && !targetCol.IsAutoIncrement)
            {
                missingRequired.Add(targetCol.Name);
            }
        }

        return (commonPairs, missingRequired);
    }

    private static async Task<bool> TableHasRowsAsync(
        DbConnection connection,
        string schemaName,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT 1 FROM {QuoteTable(schemaName, tableName)} LIMIT 1;";
        var value = await cmd.ExecuteScalarAsync(cancellationToken);
        return value is not null && value is not DBNull;
    }

    private static async Task ExecuteNonQueryAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandTimeout = 300;
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void ValidateIdentifier(string identifier, string paramName)
    {
        if (!SafeIdentifierPattern.IsMatch(identifier))
            throw new ArgumentException($"Invalid MySQL identifier: '{identifier}'.", paramName);
    }

    private static string QuoteIdentifier(string identifier) =>
        "`" + identifier.Replace("`", "``") + "`";

    private static string QuoteTable(string schema, string table) =>
        $"{QuoteIdentifier(schema)}.{QuoteIdentifier(table)}";
}
