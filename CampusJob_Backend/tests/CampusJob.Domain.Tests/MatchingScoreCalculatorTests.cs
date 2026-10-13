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
    public void TimeRange_OverlapsWith_ShouldReturnTrue_WhenRangesOverlap()
    {
        // Arrange
        var shift1 = new TimeRange(TimeSpan.FromHours(8), TimeSpan.FromHours(12));
        var shift2 = new TimeRange(TimeSpan.FromHours(10), TimeSpan.FromHours(14));

        // Act & Assert
        Assert.True(shift1.OverlapsWith(shift2));
    }
}
