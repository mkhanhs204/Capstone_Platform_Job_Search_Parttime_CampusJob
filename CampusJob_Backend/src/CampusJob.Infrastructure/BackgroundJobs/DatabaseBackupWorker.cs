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

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class DatabaseBackupWorker(
    IServiceScopeFactory scopes,
    IOptions<BackupOption> options,
    ILogger<DatabaseBackupWorker> logger) : BackgroundService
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
        await using var scope = scopes.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<CampusJobDbContext>();

        var engine = scope.ServiceProvider
            .GetRequiredService<IDatabaseBackupEngine>();

        await EnsureScheduledAsync(db, cancellationToken);

        var now = DateTime.UtcNow;

        // Khôi phục công việc bị bỏ lại khi worker cũ dừng.
        var expired = db.BackupRecords.Where(x =>
            x.Status == BackupRecordStatus.Creating &&
            (x.LeaseUntilUtc == null || x.LeaseUntilUtc <= now));

        await expired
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

        BackupArtifact artifact;

        try
        {
            artifact = await engine.CreateAsync(
                id, executionToken, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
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

            await Owned(db, id, executionToken, now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, BackupRecordStatus.Failed)
                    .SetProperty(x => x.CompletedAtUtc, (DateTime?)now)
                    .SetProperty(x => x.ErrorMessage, message)
                    .SetProperty(x => x.ExecutionToken, (string?)null)
                    .SetProperty(x => x.LeaseUntilUtc, (DateTime?)null),
                    cancellationToken);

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
            logger.LogWarning(
                "Backup {Id} lost its lease; artifact {Key} was not attached.",
                id, artifact.StorageKey);
        }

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
