using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobTimeSlotDetailDto
{
    public long Id { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int Vacancies { get; init; }
    public int TotalApplications { get; init; }
    public int ConfirmedCount { get; init; }
    public int ActiveOfferedCount { get; init; }
    public bool HasApplications { get; init; }
}

public record JobCandidateCriterionDetailDto(
    long Id = 0,
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false,
    string EvaluatedBy = "AI"
);

public record RecruiterJobDetailDto
{
    public long Id { get; init; }
    public string RecruiterId { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public string? CoverImageUrl { get; init; }
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public JobLocationSource LocationSource { get; init; } = JobLocationSource.LegacyUnverified;
    public DateTime? LocationConfirmedAtUtc { get; init; }
    public string? ProvinceCode { get; init; }
    public string? WardCode { get; init; }
    public string? LegacyDistrictCode { get; init; }
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; }
    public JobStatus Status { get; init; }
    public bool IsHidden { get; init; }
    public JobAiModerationStatus AiModerationStatus { get; init; }
    public decimal? AiConfidenceScore { get; init; }
    public JobManagerModerationStatus ManagerModerationStatus { get; init; }
    public string? ModerationReason { get; init; }
    public string? ModerationReasonSource { get; init; }
    public string? AiModerationReason { get; init; }
    public string? ManagerModerationNote { get; init; }
    public bool IsResubmittedAfterChangesRequested { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public JobType JobType { get; init; } = JobType.SpecificShift;
    public int Vacancies { get; init; } = 1;
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; } = false;
    public int TotalApplications { get; init; }
    public int TotalConfirmed { get; init; }
    public IReadOnlyList<JobRecurringShiftDto> RecurringShifts { get; init; } = Array.Empty<JobRecurringShiftDto>();
    public IReadOnlyList<JobTimeSlotDetailDto> Shifts { get; init; } = Array.Empty<JobTimeSlotDetailDto>();
    public IReadOnlyList<JobCandidateCriterionDetailDto> CandidateCriteria { get; init; } = Array.Empty<JobCandidateCriterionDetailDto>();
}
