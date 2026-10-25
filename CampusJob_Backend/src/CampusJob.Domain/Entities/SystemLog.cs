using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to system_logs.</summary>
public class SystemLog : BaseEntity<long>
{
    public string? ActorUserId { get; set; }
    public string? ActorDisplayName { get; set; }
    public string EventType { get; set; } = string.Empty;
    public SystemLogCategory Category { get; set; } = SystemLogCategory.System;
    public SystemLogLevel Level { get; set; } = SystemLogLevel.Information;
    public string Message { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? TraceId { get; set; }
    public string? RequestMethod { get; set; }
    public string? RequestPath { get; set; }
    public int? StatusCode { get; set; }
    public long? DurationMilliseconds { get; set; }
    public string? DetailsJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
