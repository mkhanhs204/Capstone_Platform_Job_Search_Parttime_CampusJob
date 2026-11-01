using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class BackupRestoreHistoryRepository(CampusJobDbContext context): IBackupRestoreHistoryRepository
{
    public async Task<BackupSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var backups = context.BackupRecords.AsNoTracking();
        var restores = context.RestoreHistories.AsNoTracking();
        var total = await backups.CountAsync(cancellationToken);
        var completed = await backups.CountAsync(row => row.Status == BackupRecordStatus.Completed, cancellationToken);
        var pending = await backups.CountAsync(row => row.Status == BackupRecordStatus.Queued || row.Status == BackupRecordStatus.Creating, cancellationToken);
        var runningRestore = await restores.AnyAsync(row => row.Status == RestoreHistoryStatus.Queued || row.Status == RestoreHistoryStatus.Running, cancellationToken);
        var latestBackup = await backups.OrderByDescending(row => row.CreatedAtUtc).ThenByDescending(row => row.Id).FirstOrDefaultAsync(cancellationToken);
        var latestRestore = await restores.Include(row => row.Backup).OrderByDescending(row => row.RequestedAtUtc).ThenByDescending(row => row.Id).FirstOrDefaultAsync(cancellationToken);
        return new(total, completed, pending, pending > 0 || runningRestore,
            latestBackup == null ? null : ToBackupDto(latestBackup),
            latestRestore == null ? null : new RestoreHistoryDto
            {
                Id = latestRestore.Id, BackupId = latestRestore.BackupId, BackupName = latestRestore.Backup.BackupName,
                Status = latestRestore.Status.ToString().ToUpperInvariant(), RequestedByUserId = latestRestore.RequestedByUserId,
                Reason = latestRestore.Reason, RequestedAtUtc = AsUtc(latestRestore.RequestedAtUtc),
                StartedAtUtc = AsUtc(latestRestore.StartedAtUtc), CompletedAtUtc = AsUtc(latestRestore.CompletedAtUtc),
                TargetDatabase = latestRestore.TargetDatabase, ErrorMessage = latestRestore.ErrorMessage
            }, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<BackupHistoryDto>> GetBackupsAsync(
        GetBackupsQuery request,
        CancellationToken cancellationToken = default)
    {
        var query = context.BackupRecords.AsNoTracking();

        if (request.AfterId.HasValue)
            query = query.Where(x => x.Id < request.AfterId.Value);

        if (request.Status.HasValue)
            query = query.Where(x => x.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(x => x.BackupName.Contains(search));
        }

        if (request.FromUtc.HasValue)
        {
            var from = request.FromUtc.Value.UtcDateTime;
            query = query.Where(x => x.CreatedAtUtc >= from);
        }

        if (request.ToUtc.HasValue)
        {
            var to = request.ToUtc.Value.UtcDateTime;
            query = query.Where(x => x.CreatedAtUtc < to);
        }

        var rows = await query
            .OrderByDescending(x => x.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);

        return rows.Select(ToBackupDto).ToArray();
    }

    public async Task<BackupRecord?> GetBackupAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.BackupRecords
            .AsNoTracking()
            .Where(x => x.Id == id)
            .SingleOrDefaultAsync(cancellationToken);

        return row;
    }

    public async Task<IReadOnlyList<RestoreHistoryDto>> GetRestoresAsync(
        GetRestoresQuery request,
        CancellationToken cancellationToken = default)
    {
        var query = context.RestoreHistories.AsNoTracking();

        if (request.AfterId.HasValue)
            query = query.Where(x => x.Id < request.AfterId.Value);

        if (request.BackupId.HasValue)
            query = query.Where(x => x.BackupId == request.BackupId.Value);

        if (request.Status.HasValue)
            query = query.Where(x => x.Status == request.Status.Value);

        if (request.FromUtc.HasValue)
        {
            var from = request.FromUtc.Value.UtcDateTime;
            query = query.Where(x => x.RequestedAtUtc >= from);
        }

        if (request.ToUtc.HasValue)
        {
            var to = request.ToUtc.Value.UtcDateTime;
            query = query.Where(x => x.RequestedAtUtc < to);
        }

        var rows = await query
            .OrderByDescending(x => x.Id)
            .Take(request.Limit + 1)
            .Select(x => new
            {
                x.Id, x.BackupId, x.Backup.BackupName, x.Status,
                x.RequestedByUserId, x.Reason, x.RequestedAtUtc,
                x.StartedAtUtc, x.CompletedAtUtc, x.TargetDatabase, x.ErrorMessage
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new RestoreHistoryDto
        {
            Id = row.Id,
            BackupId = row.BackupId,
            BackupName = row.BackupName,
            Status = row.Status.ToString().ToUpperInvariant(),
            RequestedByUserId = row.RequestedByUserId,
            Reason = row.Reason,
            RequestedAtUtc = AsUtc(row.RequestedAtUtc),
            StartedAtUtc = AsUtc(row.StartedAtUtc),
            CompletedAtUtc = AsUtc(row.CompletedAtUtc),
            TargetDatabase = row.TargetDatabase,
            ErrorMessage = row.ErrorMessage
        }).ToArray();
    }

    public async Task<RestoreHistory?> GetRestoreAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
         var row =await context.RestoreHistories
            .AsNoTracking()
            .Include(x => x.Backup)
             .Where(x => x.Id == id)
            .SingleOrDefaultAsync(cancellationToken);
        return row;
    }
    private static DateTimeOffset AsUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? AsUtc(DateTime? value) =>
        value.HasValue ? AsUtc(value.Value) : null;

    public async Task CreateBackup(BackupRecord record, CancellationToken cancellationToken = default)
    {

        var exists = await context.BackupRecords.AnyAsync(
            x => x.BackupName == record.BackupName, cancellationToken);

        if (exists)
        {
            throw new AppException(
                ErrorCode.BackupNameAlreadyExists);
        }

        context.BackupRecords.Add(record);

    }

    private static BackupHistoryDto ToBackupDto(BackupRecord row) => new()
    {
        Id = row.Id,
        BackupName = row.BackupName,
        Status = row.Status.ToString().ToUpperInvariant(),
        RequestedByUserId = row.RequestedByUserId,
        Reason = row.Reason,
        CreatedAtUtc = AsUtc(row.CreatedAtUtc),
        StartedAtUtc = row.StartedAtUtc.HasValue ? AsUtc(row.StartedAtUtc.Value) : null,
        CompletedAtUtc = row.CompletedAtUtc.HasValue ? AsUtc(row.CompletedAtUtc.Value) : null,
        SizeBytes = row.SizeBytes,
        Sha256 = row.Sha256,
        ErrorMessage = row.ErrorMessage,
        AttemptCount = row.AttemptCount
    };

    public void AddRestore(RestoreHistory restore)
    {
        context.RestoreHistories.Add(restore);
    }
}
