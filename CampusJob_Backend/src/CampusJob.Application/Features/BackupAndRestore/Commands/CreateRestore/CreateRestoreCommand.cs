using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateRestore
{
    public sealed class CreateRestoreCommand
    {
        public long BackupId { get; set; }

        public string Reason { get; set; } = string.Empty;

        public bool ApplyToPrimary { get; set; } = false;
    }
}
