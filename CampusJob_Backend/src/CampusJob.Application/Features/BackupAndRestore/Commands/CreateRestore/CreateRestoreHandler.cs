using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateRestore;

public sealed class CreateRestoreHandler(
    BackupHistoryAccessGuard access,
    ICurrentUser currentUser,
    IBackupRestoreHistoryRepository repository,
    IUnitOfWork unitOfWork,
    IDatabaseRestoreEngine engine)
{
    public async Task<Result<CreateRestoreResponse>> HandleAsync(
        CreateRestoreCommand command,
        CancellationToken cancellationToken = default)
    {
        await access.RequireAdminAsync(cancellationToken);
        ArgumentNullException.ThrowIfNull(command);

        var errors = new Dictionary<string, string[]>();

        if (command.BackupId <= 0)
        {
            errors[nameof(command.BackupId)] =
                ["BackupId must be greater than zero."];
        }

        var reason = command.Reason?.Trim();

        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            errors[nameof(command.Reason)] =
                ["Reason must contain between 1 and 500 characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (!engine.IsEnabled)
            throw new AppException(ErrorCode.RestoreUnavailable);

        var backup = await repository.GetBackupAsync(
            command.BackupId,
            cancellationToken);

        if (backup is null)
            throw new NotFoundException("Backup", command.BackupId);

        if (backup.Status != BackupRecordStatus.Completed ||
            string.IsNullOrWhiteSpace(backup.StorageKey) ||
            backup.SizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(backup.Sha256))
        {
            throw new AppException(ErrorCode.BackupNotRestorable);
        }

        var effectiveReason = command.ApplyToPrimary
            ? "[APPLY_TO_PRIMARY] " + reason
            : reason;

        var restore = new RestoreHistory
        {
            BackupId = backup.Id,
            RequestedByUserId = currentUser.UserId!,
            Reason = effectiveReason,
            RequestedAtUtc = DateTime.UtcNow,
            Status = RestoreHistoryStatus.Queued,
            TargetDatabase =
                "campusjob_restore_" + Guid.NewGuid().ToString("N")
        };

        repository.AddRestore(restore);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<CreateRestoreResponse>.Success(
            new CreateRestoreResponse(
                restore.Id,
                restore.TargetDatabase!,
                "QUEUED"));
    }
}
