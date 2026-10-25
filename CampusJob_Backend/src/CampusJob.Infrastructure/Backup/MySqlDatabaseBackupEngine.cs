using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Backup
{
    public sealed class MySqlDatabaseBackupEngine(IOptions<BackupOption> options, ILogger<MySqlDatabaseBackupEngine> logger) : IDatabaseBackupEngine
    {
        public Task<BackupArtifact> CreateAsync(long backupId, string executionToken, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (backupId <= 0 ||
           !Guid.TryParseExact(executionToken, "N", out _))
            {
                throw new ArgumentException(
                    "Invalid backup ID or execution token.");
            }
            throw new NotImplementedException();
        }
       
    }
}
