using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public record CreateJobPostingCommand
{
    public int CategoryId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public bool Urgent { get; init; } = false;
    public string Address { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; } = SalaryType.Hourly;
    public DateTime? ExpiredAtUtc { get; init; }
    public bool PublishNow { get; init; }

    public List<CreateJobShiftInput> Shifts { get; init; } = new();
    public List<CreateJobSkillInput> RequiredSkills { get; init; } = new();
    public List<CreateJobCriterionInput> CandidateCriteria { get; init; } = new();
}
