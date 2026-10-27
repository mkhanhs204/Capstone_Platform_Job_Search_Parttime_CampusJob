using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public sealed class SystemLogDetailDto
    {
        public long Id { get; set; }
        public string? ActorUserId { get; set; }
        public string? ActorDisplayName { get; set; }
        public string EventType { get; set; } = string.Empty;
        public SystemLogCategory Category { get; set; }
        public SystemLogLevel Level { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Source { get; set; }
        public string? TraceId { get; set; }
        public string? RequestMethod { get; set; }
        public string? RequestPath { get; set; }
        public int? StatusCode { get; set; }
        public long? DurationMilliseconds { get; set; }
        public string? DetailsJson { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}
