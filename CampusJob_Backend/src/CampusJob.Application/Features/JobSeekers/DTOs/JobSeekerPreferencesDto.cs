namespace CampusJob.Application.Features.JobSeekers.DTOs
{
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
        IReadOnlyCollection<CategoryOptionDto> AvailableCategories

    );
}
