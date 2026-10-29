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

            var dto = new RestoreHistoryDto
            {
                Id = row.Id,
                BackupId = row.BackupId,
                BackupName = row.Backup.BackupName,
                Status = row.Status.ToString().ToUpperInvariant(),
                RequestedByUserId = row.RequestedByUserId,
                Reason = row.Reason,
                RequestedAtUtc = AsUtc(row.RequestedAtUtc),
                StartedAtUtc = row.StartedAtUtc.HasValue
                    ? AsUtc(row.StartedAtUtc.Value) : null,
                CompletedAtUtc = row.CompletedAtUtc.HasValue
                    ? AsUtc(row.CompletedAtUtc.Value) : null,
                TargetDatabase = row.TargetDatabase,
                ErrorMessage = row.ErrorMessage
            };

            return Result<RestoreHistoryDto>.Success(dto);
        }

        private static DateTimeOffset AsUtc(DateTime value) =>
            new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }
}
