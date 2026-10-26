using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Report.Queries.GetReports;

using CampusJob.Application.Features.Report.DTOs;

public sealed class GetReportsQuery : ReportFilters
{
    public long? AfterId { get; set; }
    public int Limit { get; set; } = 10;
    public string? ReporterId { get; set; }
}
