using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobSearchCriteriaDto(
    string? Keyword = null,
    int? CategoryId = null,
    IReadOnlyCollection<int>? CategoryIds = null,
    decimal? MinSalary = null,
    decimal? MaxSalary = null,
    bool? Urgent = null,
    DateOnly? WorkDate = null,
    TimeSpan? StartTime = null,
    TimeSpan? EndTime = null,
    JobType? JobType = null,
    bool? IsRemote = null,
    string? ProvinceName = null,
    string? DistrictName = null,
    SalaryType? SalaryType = null,
    string? ProvinceCode = null,
    string? WardCode = null,
    string? LegacyDistrictCode = null,
    string? LegacyDistrictName = null,
    IReadOnlySet<string>? MappedWardCodes = null
);
