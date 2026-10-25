using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Queries
{
    public abstract class HistoryQuery
    {
        public long? AfterId { get; set; }
        public int Limit { get; set; } = 20;
        public DateTimeOffset? FromUtc { get; set; }
        public DateTimeOffset? ToUtc { get; set; }
    }
}
