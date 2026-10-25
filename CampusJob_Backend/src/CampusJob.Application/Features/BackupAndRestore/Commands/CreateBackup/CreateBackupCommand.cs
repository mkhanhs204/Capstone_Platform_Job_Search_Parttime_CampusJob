using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup
{
    public sealed class CreateBackupCommand
    {
        public string BackupName { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }
}
