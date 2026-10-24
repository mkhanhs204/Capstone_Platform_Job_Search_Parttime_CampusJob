namespace CampusJob.Application.Features.Report.DTOs;

public sealed class ReportsResponseDto
{
    public IReadOnlyList<ReportDto> Items { get; set; } = Array.Empty<ReportDto>();
    public bool HasMore { get; set; }
    public long? NextAfterId { get; set; }
}
