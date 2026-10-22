using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public sealed class GetSystemLogsRequest
    {
        public string? Search { get; set; }
        public string? EventType { get; set; }
        public SystemLogCategory? Category { get; set; }
        public SystemLogLevel? Level { get; set; }
        public DateTime? FromUtc { get; set; }
        public DateTime? ToUtc { get; set; }
        public long? AfterId { get; set; }
        public int Limit { get; set; } = 20;

    }
}
