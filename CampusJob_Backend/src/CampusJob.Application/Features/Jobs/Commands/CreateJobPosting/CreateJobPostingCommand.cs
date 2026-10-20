using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingCommand
{
    public int CategoryId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; }  = string.Empty;

    public string? Requirements { get; set; }
    public bool Urgent { get; set; } = false;
    public string Address { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public decimal? Salary { get; set; }
    public DateTime? ExpiredAtUtc { get; set; }
    public bool PublishNow { get; set; } 

    public List<CreateJobShiftInput> Shifts { get; set; } = new();
    public List<CreateJobSkillInput> RequiredSkills { get; set; } = new();
    public List<CreateJobCriterionInput> CandidateCriteria { get; set; } = new();
}