using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.BackupAndRestore.DTOs;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupSummary;

public sealed class GetBackupSummaryHandler(BackupHistoryAccessGuard access, IBackupRestoreHistoryRepository repository)
{
    public async Task<Result<BackupSummaryDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        await access.RequireAdminAsync(cancellationToken);
        return Result<BackupSummaryDto>.Success(await repository.GetSummaryAsync(cancellationToken));
    }
}
