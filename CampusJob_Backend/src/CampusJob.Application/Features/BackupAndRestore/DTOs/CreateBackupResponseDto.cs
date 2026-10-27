using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.DTOs
{
    public sealed record CreateBackupResponseDto(
    long BackupId,
    string Status);
}
