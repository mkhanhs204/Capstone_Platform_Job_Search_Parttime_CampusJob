using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoreDetail
{
    public sealed class GetRestoreDetailHandler(
    BackupHistoryAccessGuard access,
    HistoryQueryValidator validator,
    IBackupRestoreHistoryRepository repository)
    {
        public async Task<Result<RestoreHistoryDto>> HandleAsync(
           long id,
           CancellationToken cancellationToken = default)
        {
            await access.RequireAdminAsync(cancellationToken);
            validator.ValidateId(id);

            var row = await repository.GetRestoreAsync(
                id, cancellationToken);

            if (row is null)
                throw new NotFoundException("Restore history", id);

            return Result<RestoreHistoryDto>.Success(row);
        }
    }
}
