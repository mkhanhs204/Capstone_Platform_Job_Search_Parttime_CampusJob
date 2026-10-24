using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Report.Queries.GetReports;

public sealed class GetReportsQuery
{
    public long? AfterId { get; set; }
    public int Limit { get; set; } = 10;
    public ReportStatus? Status { get; set; }
}
