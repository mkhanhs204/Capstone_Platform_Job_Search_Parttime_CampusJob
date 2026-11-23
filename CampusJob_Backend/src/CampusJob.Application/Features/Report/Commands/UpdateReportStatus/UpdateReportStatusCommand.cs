using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.UpdateReportStatus;

public sealed class UpdateReportStatusCommand
{
    public ReportStatus? Status { get; set; }
    public string? Reason { get; set; }
    public string? Action { get; set; }
}
