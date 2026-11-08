using System.Security.Cryptography;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Backup;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MySqlConnector;
using System.Diagnostics;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class DatabaseBackupWorker(
    IServiceScopeFactory scopes,
    IOptions<BackupOption> options,
    ILogger<DatabaseBackupWorker> logger, ISystemAudit? audit = null) : BackgroundService
{
    private const int MaxAttempts = 3;

    private DateOnly? scheduledDate;

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Database backup worker is disabled.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessOneAsync(stoppingToken))
                    continue;
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (audit is not null) await audit.WriteAsync(AuditLog.Create("JOB_FAILED", "Vòng xử lý sao lưu gặp lỗi.", new { job = nameof(DatabaseBackupWorker) }, level: SystemLogLevel.Error, exception: ex, metadata: new(Source: nameof(DatabaseBackupWorker))));
                logger.LogError(
                    ex, "Backup worker iteration failed.");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task<bool> ProcessOneAsync(
        CancellationToken cancellationToken)
    {
        using var auditScope = AuditLog.Begin(new(Source: nameof(DatabaseBackupWorker)));
        await using var scope = scopes.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<CampusJobDbContext>();

        var engine = scope.ServiceProvider
            .GetRequiredService<IDatabaseBackupEngine>();

        await EnsureScheduledAsync(db, cancellationToken);

        // Tự động nhận diện bản sao lưu đã có file hoàn chỉnh trên đĩa nhưng worker bị ngắt trước khi kịp cập nhật DB
        var creatingRecords = await db.BackupRecords
            .Where(x => x.Status == BackupRecordStatus.Creating)
            .ToListAsync(cancellationToken);

        foreach (var rec in creatingRecords)
        {
            var storageDir = options.Value.StorageDirectory;
            if (Directory.Exists(storageDir))
            {
                var files = Directory.GetFiles(storageDir, $"backup-{rec.Id}-*.sql.gz");
                if (files.Length > 0)
                {
                    var file = new FileInfo(files[0]);
                    if (file.Exists && file.Length > 0)
                    {
                        await using var stream = file.OpenRead();
                        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();
                        rec.Status = BackupRecordStatus.Completed;
                        rec.StorageKey = file.Name;
                        rec.SizeBytes = file.Length;
                        rec.Sha256 = hash;
                        rec.CompletedAtUtc = file.LastWriteTimeUtc;
                        rec.ExecutionToken = null;
                        rec.LeaseUntilUtc = null;
                        rec.ErrorMessage = null;
                        await db.SaveChangesAsync(cancellationToken);
                        logger.LogInformation("Recovered completed backup record {Id} from disk file {FileName}.", rec.Id, file.Name);
                    }
                }
            }
        }

        var now = DateTime.UtcNow;

        // Khôi phục công việc bị bỏ lại khi worker cũ dừng.
        var expired = db.BackupRecords.Where(x =>
            x.Status == BackupRecordStatus.Creating &&
            (x.LeaseUntilUtc == null || x.LeaseUntilUtc <= now));

        var abandonedCount = await expired
            .Where(x => x.AttemptCount >= MaxAttempts)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, BackupRecordStatus.Failed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                .SetProperty(
                    x => x.ErrorMessage,
                    "Worker lease expired too many times.")
                .SetProperty(x => x.ExecutionToken, (string?)null)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null),
                cancellationToken);

        if (abandonedCount > 0 && audit is not null)
            await audit.WriteAsync(AuditLog.Create("BACKUP_RECOVERY_FAILED", "Các tác vụ sao lưu hết hạn đã vượt số lần thử lại.", new { affectedRecords = abandonedCount, errorCode = "LEASE_EXPIRED", maxAttempts = MaxAttempts }, level: SystemLogLevel.Error));

        await expired
            .Where(x => x.AttemptCount < MaxAttempts)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, BackupRecordStatus.Queued)
                .SetProperty(x => x.ExecutionToken, (string?)null)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null),
                cancellationToken);

        var id = await db.BackupRecords
            .AsNoTracking()
            .Where(x => x.Status == BackupRecordStatus.Queued)
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (id == 0)
            return false;

        var executionToken = Guid.NewGuid().ToString("N");

        now = DateTime.UtcNow;
        var leaseUntil = now.AddMinutes(options.Value.LeaseMinutes);
        var claimed = await db.BackupRecords
            .Where(x =>
                x.Id == id &&
                x.Status == BackupRecordStatus.Queued)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, BackupRecordStatus.Creating)
                .SetProperty(x => x.ExecutionToken, executionToken)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)leaseUntil)
                .SetProperty(x => x.StartedAtUtc, (DateTime?)now)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)null)
                .SetProperty(x => x.ErrorMessage, (string?)null)
                .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1),
                cancellationToken);

        if (claimed != 1)
            return false;

        var request = await db.BackupRecords.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new { row.RequestedByUserId, row.AttemptCount }).SingleAsync(cancellationToken);
        var watch = Stopwatch.StartNew();
        await OperationAudit.RecordAsync(audit, "BACKUP", "STARTED", id, request.RequestedByUserId, attempt: request.AttemptCount);

        BackupArtifact artifact;

        try
        {
            artifact = await engine.CreateAsync(
                id, executionToken, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            await OperationAudit.RecordAsync(audit, "BACKUP", "INTERRUPTED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, request.AttemptCount);
            // Giữ lease để worker sau khôi phục khi ứng dụng chạy lại.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex, "Could not create backup {Id}.", id);

            now = DateTime.UtcNow;

            var message = ex is TimeoutException
                ? "Backup timed out."
                : "Backup creation failed. Check server logs.";

            var failed = await Owned(db, id, executionToken, now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, BackupRecordStatus.Failed)
                    .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                    .SetProperty(x => x.ErrorMessage, message)
                    .SetProperty(x => x.ExecutionToken, (string?)null)
                    .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null),
                    cancellationToken);

            if (failed == 1) await OperationAudit.RecordAsync(audit, "BACKUP", "FAILED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, request.AttemptCount, exception: ex);

            return true;
        }

        now = DateTime.UtcNow;

        var completed = await Owned(db, id, executionToken, now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, BackupRecordStatus.Completed)
                .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                .SetProperty(x => x.StorageKey, artifact.StorageKey)
                .SetProperty(x => x.SizeBytes, (long?)artifact.SizeBytes)
                .SetProperty(x => x.Sha256, artifact.Sha256)
                .SetProperty(x => x.ErrorMessage, (string?)null)
                .SetProperty(x => x.ExecutionToken, (string?)null)
                .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null),
                cancellationToken);

        if (completed == 0)
        {
            await OperationAudit.RecordAsync(audit, "BACKUP", "LEASE_LOST", id, request.RequestedByUserId, watch.ElapsedMilliseconds, request.AttemptCount);
            logger.LogWarning(
                "Backup {Id} lost its lease; artifact {Key} was not attached.",
                id, artifact.StorageKey);
        }
        else await OperationAudit.RecordAsync(audit, "BACKUP", "COMPLETED", id, request.RequestedByUserId, watch.ElapsedMilliseconds, request.AttemptCount);

        return true;
    }

    private static IQueryable<BackupRecord> Owned(
        CampusJobDbContext db,
        long id,
        string token,
        DateTime now)
    {
        return db.BackupRecords.Where(x =>
            x.Id == id &&
            x.Status == BackupRecordStatus.Creating &&
            x.ExecutionToken == token &&
            x.LeaseUntilUtc > now);
    }

    private async Task EnsureScheduledAsync(
        CampusJobDbContext db,
        CancellationToken cancellationToken)
    {
        if (!options.Value.AutomaticEnabled)
            return;

        var vietnamNow = DateTime.UtcNow.AddHours(7);
        var today = DateOnly.FromDateTime(vietnamNow);

        if (vietnamNow.Hour < options.Value.DailyHourVietnam ||
            scheduledDate == today)
        {
            return;
        }

        var name = "auto-daily-" + today.ToString(
            "yyyyMMdd",
            System.Globalization.CultureInfo.InvariantCulture);

        var exists = await db.BackupRecords.AnyAsync(
            x => x.BackupName == name,
            cancellationToken);

        if (!exists)
        {
            var record = new BackupRecord
            {
                BackupName = name,
                Reason = "Scheduled daily backup.",
                Status = BackupRecordStatus.Queued,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.BackupRecords.Add(record);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is MySqlException { Number: 1062 } mysql &&
                mysql.Message.Contains(
                    "ux_backup_name",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Instance khác đã tạo yêu cầu backup của ngày này.
                db.Entry(record).State = EntityState.Detached;
            }
        }

        scheduledDate = today;
    }
}
