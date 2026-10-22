namespace CampusJob.API.Contracts.SystemReports;

public sealed class GetSystemLogReportRequest
{
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
}
