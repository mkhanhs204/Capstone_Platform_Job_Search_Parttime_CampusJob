namespace CampusJob.Application.Features.SystemLog.DTOs;

public sealed class SystemLogReportDto
{
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public string TimeZone => "Asia/Ho_Chi_Minh";
    public DateTime GeneratedAtUtc { get; set; }
    public long TotalEvents { get; init; }
    public long FailedLogins { get; init; }
    public long ErrorEvents { get; init; }
    public long SecurityEvents { get; init; }
    public long DataChanges { get; init; }
    public IReadOnlyList<SystemLogReportGroupDto> ByCategory { get; init; } = [];
    public IReadOnlyList<SystemLogReportGroupDto> ByLevel { get; init; } = [];
    public IReadOnlyList<SystemLogReportGroupDto> TopEventTypes { get; init; } = [];
    public IReadOnlyList<SystemLogDailyReportDto> DailyTrend { get; set; } = [];
}

public sealed record SystemLogReportGroupDto(string Name, long Count);

public sealed record SystemLogDailyReportDto(DateOnly Date, long Count);
