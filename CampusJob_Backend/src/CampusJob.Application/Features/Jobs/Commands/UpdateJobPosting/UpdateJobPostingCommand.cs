using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public record UpdateJobPostingCommand
{
    [JsonIgnore]
    public long JobId { get; init; }
    public int CategoryId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public JobLocationOrigin LocationOrigin { get; init; } = JobLocationOrigin.Unchanged;
    public bool IsGeocodeFallback { get; init; } = false;
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; } = SalaryType.Hourly;
    public JobType? JobType { get; init; }
    public int Vacancies { get; init; } = 1;
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; } = false;
    public DateTime? ExpiredAtUtc { get; init; }
    public bool PublishNow { get; init; }
    public bool HasPendingCoverImage { get; init; } = false;
    public bool HasPendingCoverRemoval { get; init; } = false;
    public List<UpdateJobShiftInput> Shifts { get; init; } = new();
    public List<UpdateRecurringShiftInput> RecurringShifts { get; init; } = new();
    public List<UpdateJobCriterionInput> CandidateCriteria { get; init; } = new();
}
