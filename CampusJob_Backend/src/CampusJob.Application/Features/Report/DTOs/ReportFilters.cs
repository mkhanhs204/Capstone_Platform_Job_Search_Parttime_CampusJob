using CampusJob.Application.Common.Models;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.DTOs;

public class ReportFilters : ListFilters
{
    public ReportStatus? Status { get; set; }
    public ReportTargetType? TargetType { get; set; }
    public string? TargetId { get; set; }
}
