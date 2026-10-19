using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Report.Commands.CreateReport;

public sealed class CreateReportCommand
{
    public ReportTargetType? TargetType { get; set; }
    public string? TargetId { get; set; }
    public string? Reason { get; set; }
}
