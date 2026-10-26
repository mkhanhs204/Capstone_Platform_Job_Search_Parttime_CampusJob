using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.DTOs
{
    public sealed record CreateRestoreResponse(
    long RestoreId,
    string TargetDatabase,
    string Status);
}
