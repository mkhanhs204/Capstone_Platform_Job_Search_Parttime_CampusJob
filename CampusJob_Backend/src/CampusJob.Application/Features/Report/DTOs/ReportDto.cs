using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;

namespace CampusJob.Application.Features.Report.DTOs;

public sealed class ReportDto
{
    public long Id { get; set; }
    public string ReporterId { get; set; } = string.Empty;
    public string? ReporterName { get; set; }
    public string? ReporterEmail { get; set; }
    public ReportTargetType TargetType { get; set; }
    public string TargetId { get; set; } = string.Empty;
    public string? TargetTitle { get; set; }
    public string Reason { get; set; } = string.Empty;
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? ResolutionAction { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
