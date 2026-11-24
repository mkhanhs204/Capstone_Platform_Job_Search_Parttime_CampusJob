using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

namespace CampusJob.Application.Features.Preferences;

public static class JobSeekerPreferenceRules
{
    public const decimal MaxAllowedDistanceKm = 500.00m;
    public const decimal MaxAllowedWeight = 99.99m;
    public const decimal MaxAllowedSalaryPerHour = 100_000_000.00m;
    public const int MinAlertThreshold = 50;
    public const int MaxAlertThreshold = 95;
    public const int DefaultAlertThreshold = 80;

    public static decimal RoundTwo(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static void ValidateUpdatePreferences(UpdateJobSeekerPreferencesCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // Làm tròn 2 chữ số thập phân TRƯỚC khi kiểm tra để giá trị như 0.004 không lọt qua rule > 0 rồi lưu thành 0.00
        var roundedDistance = RoundTwo(command.MaxDistanceKm);
        decimal? roundedSalary = command.ExpectedSalaryMin.HasValue
            ? RoundTwo(command.ExpectedSalaryMin.Value)
            : null;
        var roundedWeightDist = RoundTwo(command.WeightDistance);
        var roundedWeightSal = RoundTwo(command.WeightSalary);
        var roundedWeightCat = RoundTwo(command.WeightCategory);
        var roundedWeightSched = RoundTwo(command.WeightSchedule);

        // 1. Kiểm tra MaxDistanceKm (SDD IV.1.2: max_distance_km > 0, DECIMAL(6,2))
        if (roundedDistance <= 0 || roundedDistance > MaxAllowedDistanceKm)
        {
            errors[nameof(command.MaxDistanceKm)] =
                [$"Maximum distance must be greater than 0 and at most {MaxAllowedDistanceKm} km."];
        }

        // 2. Kiểm tra ExpectedSalaryMin (SDD IV.1.1: VND/giờ, nếu có nhập phải > 0)
        if (roundedSalary.HasValue &&
            (roundedSalary.Value <= 0 || roundedSalary.Value > MaxAllowedSalaryPerHour))
        {
            errors[nameof(command.ExpectedSalaryMin)] =
                ["Expected minimum salary must be greater than 0 VND/hour."];
        }

        // 3. Kiểm tra từng trọng số không âm (SDD IV.1.4: weights >= 0, DECIMAL(4,2))
        if (roundedWeightDist < 0 || roundedWeightDist > MaxAllowedWeight)
        {
            errors[nameof(command.WeightDistance)] =
                [$"Distance weight must be between 0 and {MaxAllowedWeight}."];
        }

        if (roundedWeightSal < 0 || roundedWeightSal > MaxAllowedWeight)
        {
            errors[nameof(command.WeightSalary)] =
                [$"Salary weight must be between 0 and {MaxAllowedWeight}."];
        }

        if (roundedWeightCat < 0 || roundedWeightCat > MaxAllowedWeight)
        {
            errors[nameof(command.WeightCategory)] =
                [$"Category weight must be between 0 and {MaxAllowedWeight}."];
        }

        if (roundedWeightSched < 0 || roundedWeightSched > MaxAllowedWeight)
        {
            errors[nameof(command.WeightSchedule)] =
                [$"Schedule weight must be between 0 and {MaxAllowedWeight}."];
        }

        // 4. Tổng trọng số W (sau khi làm tròn) phải lớn hơn 0 (SDD IV.1.4)
        var totalWeight = roundedWeightDist + roundedWeightSal + roundedWeightCat + roundedWeightSched;
        if (totalWeight <= 0)
        {
            errors["Weights"] =
                ["The sum of distance, salary, category, and schedule weights must be strictly greater than 0."];
        }

        // 5. Danh sách PreferredCategoryIds không được chứa số <= 0 hoặc trùng nhau (SRS 3.3)
        if (command.PreferredCategoryIds != null && command.PreferredCategoryIds.Count > 0)
        {
            if (command.PreferredCategoryIds.Any(id => id <= 0))
            {
                errors[nameof(command.PreferredCategoryIds)] =
                    ["Category IDs must be positive integers."];
            }
            else if (command.PreferredCategoryIds.Distinct().Count() != command.PreferredCategoryIds.Count)
            {
                errors[nameof(command.PreferredCategoryIds)] =
                    ["Duplicate category IDs are not allowed."];
            }
        }

        // 6. Kiểm tra ngưỡng thông báo việc làm phù hợp (50% - 95%)
        if (command.HighMatchAlertThreshold.HasValue &&
            (command.HighMatchAlertThreshold.Value < MinAlertThreshold || command.HighMatchAlertThreshold.Value > MaxAlertThreshold))
        {
            errors[nameof(command.HighMatchAlertThreshold)] =
                [$"High match alert threshold must be between {MinAlertThreshold} and {MaxAlertThreshold}."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
