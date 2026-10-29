using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;
using Xunit;

namespace CampusJob.Domain.Tests;

public class MatchingScoreCalculatorTests
{
    [Fact]
    public void CalculateScore_ShouldReturnHighScore_WhenLocationAndSalaryMatch()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(10.762622, 106.660172);
        var jobLoc = new GeoLocation(10.762622, 106.660172); // Same location
        var salary = 35000m;
        var preferredSalary = 30000m;

        // Act
        var score = calculator.CalculateScore(seekerLoc, jobLoc, salary, preferredSalary, isMatchingCategory: true);

        // Assert
        Assert.True(score >= 0.95, $"Expected score >= 0.95, but got {score}");
    }

    [Fact]
    public void Calculate_WithScoreExplanation_ShouldProvideDetailedScoresAndHighlights()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(21.0300, 105.8550); // Rất gần (~0.2km)
        var actualSalary = 40000m;
        var expectedSalary = 30000m; // Vượt kỳ vọng

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: actualSalary,
            expectedSalaryMin: expectedSalary,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            weightDistance: 2.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            maxDistanceKm: 15.0
        );

        // Assert
        Assert.True(explanation.TotalScore >= 0.90, $"Expected TotalScore >= 0.90, but got {explanation.TotalScore}");
        Assert.True(explanation.DistanceScore >= 0.90, "Expected DistanceScore >= 0.90");
        Assert.Equal(1.0, explanation.SalaryScore);
        Assert.Equal(1.0, explanation.CategoryScore);
        Assert.Equal(1.0, explanation.ScheduleScore);
        Assert.Contains(explanation.Highlights, h => h.Contains("Gần bạn"));
        Assert.Contains(explanation.Highlights, h => h.Contains("Lương cao hơn mong muốn"));
        Assert.Contains(explanation.Highlights, h => h.Contains("Đúng ngành nghề"));
        Assert.Contains(explanation.Highlights, h => h.Contains("Khớp 100%"));
    }

    [Fact]
    public void Calculate_WhenOutsideMaxDistance_ShouldHaveZeroDistanceScore()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(21.5000, 106.5000); // Rất xa (~80km)

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: 30000m,
            expectedSalaryMin: 25000m,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            maxDistanceKm: 10.0
        );

        // Assert
        Assert.Equal(0.0, explanation.DistanceScore);
    }

    [Fact]
    public void Calculate_WhenAvailabilityIsPartial_ShouldReflectInScheduleScore()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(21.0285, 105.8542);

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: 25000m,
            expectedSalaryMin: 25000m,
            isMatchingCategory: false,
            availabilityRatio: 0.5, // Rảnh 1 trong 2 ca
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0
        );

        // Assert
        Assert.Equal(0.5, explanation.ScheduleScore);
        Assert.Equal(0.0, explanation.CategoryScore);
    }

    [Fact]
    public void TimeRange_OverlapsWith_ShouldReturnTrue_WhenRangesOverlap()
    {
        // Arrange
        var shift1 = new TimeRange(TimeSpan.FromHours(8), TimeSpan.FromHours(12));
        var shift2 = new TimeRange(TimeSpan.FromHours(10), TimeSpan.FromHours(14));

        // Act & Assert
        Assert.True(shift1.OverlapsWith(shift2));
    }
}
