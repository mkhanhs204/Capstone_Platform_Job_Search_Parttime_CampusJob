using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IDatabaseRestoreEngine
    {
        bool IsEnabled { get; }

        Task RestoreAsync(
            BackupArtifact artifact,
            string targetDatabase,
            CancellationToken cancellationToken = default);
    }
}
