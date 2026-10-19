using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Report.Commands.UpdateReportStatus;

public sealed class UpdateReportStatusCommand
{
    public ReportStatus? Status { get; set; }
}
