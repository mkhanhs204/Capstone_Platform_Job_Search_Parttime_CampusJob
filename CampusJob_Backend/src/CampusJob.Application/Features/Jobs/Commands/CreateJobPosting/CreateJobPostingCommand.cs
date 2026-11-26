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
    public JobLocationOrigin? LocationOrigin { get; init; }
    public bool IsGeocodeFallback { get; init; } = false;
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; } = SalaryType.Hourly;
    public JobType JobType { get; init; } = JobType.SpecificShift;
    public int Vacancies { get; init; } = 1;
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; } = false;
    public DateTime? ExpiredAtUtc { get; init; }
    public bool PublishNow { get; init; }
    public bool HasPendingCoverImage { get; init; } = false;

    public List<CreateJobShiftInput> Shifts { get; init; } = new();
    public List<CreateRecurringShiftInput> RecurringShifts { get; init; } = new();
    public List<CreateJobCriterionInput> CandidateCriteria { get; init; } = new();
}
