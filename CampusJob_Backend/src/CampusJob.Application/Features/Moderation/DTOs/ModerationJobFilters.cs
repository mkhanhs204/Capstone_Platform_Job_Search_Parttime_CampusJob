using CampusJob.Application.Common.Models;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Moderation.DTOs;

public class ModerationJobFilters : ListFilters
{
    public string? RecruiterId { get; set; }
    public int? CategoryId { get; set; }
    public JobStatus? Status { get; set; }
    public JobAiModerationStatus? AiModerationStatus { get; set; }
    public bool? IsHidden { get; set; }
    public bool? Urgent { get; set; }
}
