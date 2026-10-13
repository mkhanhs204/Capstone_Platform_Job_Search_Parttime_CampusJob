using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Services;

public class MatchingScoreCalculator
{
    private const double WeightDistance = 0.40;
    private const double WeightSalary = 0.35;
    private const double WeightCategory = 0.25;

    public double CalculateScore(
        GeoLocation seekerLocation,
        GeoLocation jobLocation,
        decimal salaryPerHour,
        decimal preferredSalary,
        bool isMatchingCategory)
    {
        var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);
        var distanceScore = NormalizeDistance(distanceKm);
        var salaryScore = NormalizeSalary(salaryPerHour, preferredSalary);
        var categoryScore = isMatchingCategory ? 1.0 : 0.0;

        return (distanceScore * WeightDistance) +
               (salaryScore * WeightSalary) +
               (categoryScore * WeightCategory);
    }

    private static double NormalizeDistance(double distanceKm)
    {
        // 0 km -> 1.0, >= 20 km -> 0.0
        if (distanceKm <= 0) return 1.0;
        if (distanceKm >= 20) return 0.0;
        return (20.0 - distanceKm) / 20.0;
    }

    private static double NormalizeSalary(decimal actual, decimal preferred)
    {
        if (preferred <= 0) return 1.0;
        var ratio = (double)(actual / preferred);
        return Math.Clamp(ratio, 0.0, 1.0);
    }
}
