using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public class SystemLogFilters
    {
        public string? Search { get; set; }
        public string? EventType { get; set; }
        public string? ActorUserId { get; set; }
        public string? TraceId { get; set; }

        public SystemLogCategory? Category { get; set; }
        public SystemLogLevel? Level { get; set; }

        public int? StatusCode { get; set; }

        public DateTime? FromUtc { get; set; }
        public DateTime? ToUtcExclusive { get; set; }

        public string? SortDir { get; set; }
    }
}
