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

            static DateTimeOffset Utc(DateTime value) =>
    new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

            var dto = new BackupHistoryDto
            {
                Id = row.Id,
                BackupName = row.BackupName,
                Status = row.Status.ToString().ToUpperInvariant(),
                RequestedByUserId = row.RequestedByUserId,
                Reason = row.Reason,
                CreatedAtUtc = Utc(row.CreatedAtUtc),

                StartedAtUtc = row.StartedAtUtc.HasValue
                    ? Utc(row.StartedAtUtc.Value)
                    : null,

                CompletedAtUtc = row.CompletedAtUtc.HasValue
                    ? Utc(row.CompletedAtUtc.Value)
                    : null,

                SizeBytes = row.SizeBytes,
                Sha256 = row.Sha256,
                ErrorMessage = row.ErrorMessage,
                AttemptCount = row.AttemptCount
            };

            return Result<BackupHistoryDto>.Success(dto);
        }
    }
}
