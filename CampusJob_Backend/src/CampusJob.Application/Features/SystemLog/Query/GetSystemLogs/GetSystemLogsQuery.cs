using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;

public sealed class GetSystemLogsQuery
{
    public string? Search { get; set; }
    public string? EventType { get; set; }
    public SystemLogCategory? Category { get; set; }
    public SystemLogLevel? Level { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public long? AfterId { get; set; }
    public int Limit { get; set; } = 20;
    public int? PageNumber { get; set; }
    public int? PageSize { get; set; }
    public string? SortDir { get; set; }
}
