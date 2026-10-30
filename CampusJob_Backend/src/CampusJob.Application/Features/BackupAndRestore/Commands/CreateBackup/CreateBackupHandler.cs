using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup
{
    public sealed class CreateBackupHandler(
    BackupHistoryAccessGuard access,
    CreateBackupValidator validator,
    ICurrentUser currentUser,
    IBackupRestoreHistoryRepository repository,
    IUnitOfWork unitOfWork,
    IDatabaseBackupEngine engine)
    {
        public async Task<Result<long>> HandleAsync(
          CreateBackupCommand command,
          CancellationToken cancellationToken = default)
        {
            await access.RequireAdminAsync(cancellationToken);
            validator.Validate(command);

            if (!engine.IsEnabled)
                throw new AppException(ErrorCode.BackupUnavailable);

            var request = new BackupRecord
            {
                BackupName = command.BackupName.Trim(),
                Reason = string.IsNullOrWhiteSpace(command.Reason)
                    ? null
                    : command.Reason.Trim(),

               
                RequestedByUserId = currentUser.UserId!,
                Status = BackupRecordStatus.Queued,
                CreatedAtUtc = DateTime.UtcNow
            };

            await repository.CreateBackup(request, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result<long>.Success(request.Id);
        }
    }
}
