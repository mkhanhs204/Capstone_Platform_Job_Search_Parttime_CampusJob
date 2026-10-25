using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory
{
    public sealed class GetRestoreHandler(BackupHistoryAccessGuard access,
    HistoryQueryValidator validator,
    IBackupRestoreHistoryRepository repository)
    {
        public async Task<Result<HistoryPageDto<RestoreHistoryDto>>> HandleAsync(
           GetRestoresQuery query,
           CancellationToken cancellationToken = default)
        {
            await access.RequireAdminAsync(cancellationToken);
            validator.Validate(query);

            var rows = await repository.GetRestoresAsync(
                query, cancellationToken);

            var hasMore = rows.Count > query.Limit;
            var items = rows
                .Take(query.Limit)
                .ToList();

            var page = new HistoryPageDto<RestoreHistoryDto>(
                items,
                hasMore,
                hasMore ? items[^1].Id : null);

            return Result<HistoryPageDto<RestoreHistoryDto>>.Success(page);
        }
    }
}
