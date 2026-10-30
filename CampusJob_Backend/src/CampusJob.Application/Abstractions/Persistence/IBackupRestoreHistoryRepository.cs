using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IBackupRestoreHistoryRepository
    {
        Task<BackupSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<BackupHistoryDto>> GetBackupsAsync(GetBackupsQuery query,CancellationToken cancellationToken = default);
        Task<BackupRecord?> GetBackupAsync(long id,CancellationToken cancellationToken = default);
        Task<IReadOnlyList<RestoreHistoryDto>> GetRestoresAsync(GetRestoresQuery query,CancellationToken cancellationToken = default);
        Task<RestoreHistory?> GetRestoreAsync(long id,CancellationToken cancellationToken = default);
        Task CreateBackup(BackupRecord record, CancellationToken cancellationToken = default);
        void AddRestore(RestoreHistory restore);
    }
}
