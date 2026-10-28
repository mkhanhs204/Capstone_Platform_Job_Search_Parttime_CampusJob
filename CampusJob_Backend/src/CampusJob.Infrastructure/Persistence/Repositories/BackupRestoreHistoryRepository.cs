using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class BackupRestoreHistoryRepository(CampusJobDbContext context): IBackupRestoreHistoryRepository
{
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
            .Select(x => new { x.Id, x.BackupName, x.Status, x.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new BackupHistoryDto
        {
            Id = row.Id,
            BackupName = row.BackupName,
            Status = row.Status.ToString().ToUpperInvariant(),
            CreatedAtUtc = AsUtc(row.CreatedAtUtc)
        }).ToArray();
    }

    public async Task<BackupHistoryDto?> GetBackupAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.BackupRecords
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Id, x.BackupName, x.Status, x.CreatedAtUtc })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : new BackupHistoryDto
        {
            Id = row.Id,
            BackupName = row.BackupName,
            Status = row.Status.ToString().ToUpperInvariant(),
            CreatedAtUtc = AsUtc(row.CreatedAtUtc)
        };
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
            query = query.Where(x => x.StartedAtUtc >= from);
        }

        if (request.ToUtc.HasValue)
        {
            var to = request.ToUtc.Value.UtcDateTime;
            query = query.Where(x => x.StartedAtUtc < to);
        }

        var rows = await query
            .OrderByDescending(x => x.Id)
            .Take(request.Limit + 1)
            .Select(x => new { x.Id, x.BackupId, x.Backup.BackupName, x.Status, x.StartedAtUtc })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new RestoreHistoryDto
        {
            Id = row.Id,
            BackupId = row.BackupId,
            BackupName = row.BackupName,
            Status = row.Status.ToString().ToUpperInvariant(),
            StartedAtUtc = AsUtc(row.StartedAtUtc)
        }).ToArray();
    }

    public async Task<RestoreHistoryDto?> GetRestoreAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var row = await context.RestoreHistories
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Id, x.BackupId, x.Backup.BackupName, x.Status, x.StartedAtUtc })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : new RestoreHistoryDto
        {
            Id = row.Id,
            BackupId = row.BackupId,
            BackupName = row.BackupName,
            Status = row.Status.ToString().ToUpperInvariant(),
            StartedAtUtc = AsUtc(row.StartedAtUtc)
        };
    }
    private static DateTimeOffset AsUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public async Task CreateBackup(BackupRecord record, CancellationToken cancellationToken = default)
    {

        var existing =await context.BackupRecords.AsNoTracking()
            .SingleOrDefaultAsync(x=> x.BackupName== record.BackupName,cancellationToken);
 
        if (existing is not null){
            throw new Exception();
        }
           

        context.BackupRecords.Add(record);
    }

}
