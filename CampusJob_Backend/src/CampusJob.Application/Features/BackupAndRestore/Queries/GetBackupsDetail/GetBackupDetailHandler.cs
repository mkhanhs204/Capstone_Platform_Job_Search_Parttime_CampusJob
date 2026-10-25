using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsDetail
{
    public sealed class GetBackupDetailHandler(
    BackupHistoryAccessGuard access,
    HistoryQueryValidator validator,
    IBackupRestoreHistoryRepository repository)
    {
        public async Task<Result<BackupHistoryDto>> HandleAsync(
            long id,
            CancellationToken cancellationToken = default)
        {
            await access.RequireAdminAsync(cancellationToken);
            validator.ValidateId(id);

            var row = await repository.GetBackupAsync(
                id, cancellationToken);

            if (row is null)
                throw new NotFoundException("Backup", id);

            return Result<BackupHistoryDto>.Success(row);
        }
    }
}
