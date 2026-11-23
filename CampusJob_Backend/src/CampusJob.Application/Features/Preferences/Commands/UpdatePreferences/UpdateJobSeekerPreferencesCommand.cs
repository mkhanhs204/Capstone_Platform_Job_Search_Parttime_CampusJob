namespace CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

public record UpdateJobSeekerPreferencesCommand
{
    public decimal? ExpectedSalaryMin { get; init; }
    public decimal MaxDistanceKm { get; init; } = 10.00m;
    public decimal WeightDistance { get; init; } = 1.00m;
    public decimal WeightSalary { get; init; } = 1.00m;
    public decimal WeightCategory { get; init; } = 1.00m;
    public decimal WeightSchedule { get; init; } = 1.00m;
    public IReadOnlyList<int> PreferredCategoryIds { get; init; } = Array.Empty<int>();
    public bool? HighMatchAlertEnabled { get; init; }
    public int? HighMatchAlertThreshold { get; init; }
}
