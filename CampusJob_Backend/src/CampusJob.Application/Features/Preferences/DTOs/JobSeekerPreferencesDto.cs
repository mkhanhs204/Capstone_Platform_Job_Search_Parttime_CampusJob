namespace CampusJob.Application.Features.Preferences.DTOs;

public record CategoryOptionDto(
    int CategoryId,
    string Name,
    string? Description
);

public record PreferredCategoryItemDto(
    int CategoryId,
    string CategoryName
);

public record JobSeekerPreferencesDto(
    string JobSeekerId,
    decimal? ExpectedSalaryMin,
    decimal MaxDistanceKm,
    decimal WeightDistance,
    decimal WeightSalary,
    decimal WeightCategory,
    IReadOnlyCollection<PreferredCategoryItemDto> PreferredCategories,
    IReadOnlyCollection<CategoryOptionDto> AvailableCategories,
    decimal WeightSchedule = 1.00m,
    bool HighMatchAlertEnabled = false,
    int HighMatchAlertThreshold = 80
);
