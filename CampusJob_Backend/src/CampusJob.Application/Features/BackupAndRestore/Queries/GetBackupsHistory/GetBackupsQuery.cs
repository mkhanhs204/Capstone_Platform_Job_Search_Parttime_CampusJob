using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory
{
    public sealed class GetBackupsQuery:HistoryQuery
    {
        public string? Search { get; set; }
        public BackupRecordStatus? Status { get; set; }
    }
}
