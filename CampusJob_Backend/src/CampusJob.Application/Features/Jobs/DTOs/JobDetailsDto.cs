namespace CampusJob.Application.Features.Jobs.DTOs;

public record RecruiterSummaryDto(
    string Id,
    string CompanyName,
    string? CompanyAddress,
    string? AvatarUrl,
    bool IsVerified = false,
    string? VerifiedEmployerType = null,
    string? VerificationBadgeLabel = null
);

public record JobShiftDetailDto(
    long Id,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    int Vacancies,
    int RemainingVacancies
);

public record JobSkillDto(
    long SkillId,
    string SkillName,
    string? MinimumLevel
);

public record JobCriterionDto(
    long Id,
    string CriterionName,
    string CriterionValue,
    bool IsRequired
);

public record JobDetailDto(
    long Id,
    string Title,
    string Description,
    string? Requirements,
    bool Urgent,
    string Address,
    double Latitude,
    double Longitude,
    decimal? SalaryPerHour,
    DateTime CreatedAtUtc,
    DateTime? ExpiredAtUtc,
    int CategoryId,
    string CategoryName,
    RecruiterSummaryDto Recruiter,
    IReadOnlyList<JobShiftDetailDto> Shifts,
    IReadOnlyList<JobSkillDto> RequiredSkills,
    IReadOnlyList<JobCriterionDto> CandidateCriteria,
    bool IsSaved,
    bool HasApplied
) : CampusJob.Application.Features.Applications.DTOs.ApplicationWorkDetailsDto
{
    public IReadOnlyList<JobRecurringShiftDto> RecurringShifts { get; init; } = [];
    public string? CoverImageUrl { get; init; }
    public int Vacancies { get; init; }
    public int RemainingVacancies { get; init; }
}
