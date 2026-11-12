using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record RecruiterJobSummaryDto
{
    public string? CoverImageUrl { get; init; }
    public long Id { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; }
    public JobStatus Status { get; init; }
    public bool IsHidden { get; init; }
    public JobAiModerationStatus AiModerationStatus { get; init; }
    public JobManagerModerationStatus ManagerModerationStatus { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public JobType JobType { get; init; } = JobType.SpecificShift;
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; } = false;
    public int TotalShifts { get; init; }
    public int TotalRecurringShifts { get; init; }
    public int TotalVacancies { get; init; }
    public int TotalConfirmed { get; init; }
    public int TotalApplications { get; init; }
}
