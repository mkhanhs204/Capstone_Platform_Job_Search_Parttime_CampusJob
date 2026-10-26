using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory
{
    public sealed class GetBackupsHandler(BackupHistoryAccessGuard access,
    HistoryQueryValidator validator,
    IBackupRestoreHistoryRepository repository)
    {
        public async Task<Result<HistoryPageDto<BackupHistoryDto>>> HandleAsync(
        GetBackupsQuery query,
        CancellationToken cancellationToken = default)
        {
            await access.RequireAdminAsync(cancellationToken);
            validator.Validate(query);

            var rows = await repository.GetBackupsAsync(
                query, cancellationToken);

            var hasMore = rows.Count > query.Limit;
            var items = rows
                .Take(query.Limit)
                .ToList();

            var page = new HistoryPageDto<BackupHistoryDto>(
                items,
                hasMore,
                hasMore ? items.Last().Id : null);

            return Result<HistoryPageDto<BackupHistoryDto>>.Success(page);
        }
    }
}
