using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IDatabaseBackupEngine
    {
        bool IsEnabled { get; }

        Task<BackupArtifact> CreateAsync(long backupId, string executionToken, CancellationToken cancellationToken = default);
    }
}
