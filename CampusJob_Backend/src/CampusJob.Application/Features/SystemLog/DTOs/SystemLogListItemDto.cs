using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public sealed class SystemLogListItemDto
    {
        public long Id { get; set; }
        public string EventType { get; set; } = string.Empty;
        public SystemLogCategory Category { get; set; }
        public SystemLogLevel Level { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? ActorUserId { get; set; }
        public string? ActorDisplayName { get; set; }
        public string? TraceId { get; set; }
        public int? StatusCode { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}
