using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup
{
    public sealed record BackupArtifact(string StorageKey,long SizeBytes,string Sha256);
}
