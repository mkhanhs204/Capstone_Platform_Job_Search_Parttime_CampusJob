using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory
{
    public sealed class GetRestoresQuery:HistoryQuery
    {
        public long? BackupId { get; set; }
        public RestoreHistoryStatus? Status { get; set; }
    }
}
