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

    [Fact]
    public void Calculate_WithShiftSalaryType_ShouldNormalizeAndExplainCorrectly()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(21.0285, 105.8542);
        var actualEquivalentSalary = 40000m; // 160k / 4h ca
        var expectedSalary = 30000m;
        var rawSalary = 160000m;

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: actualEquivalentSalary,
            expectedSalaryMin: expectedSalary,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            salaryType: Enums.SalaryType.Shift,
            originalSalary: rawSalary
        );

        // Assert
        Assert.Equal(1.0, explanation.SalaryScore);
        Assert.Contains(explanation.Highlights, h => h.Contains("Lương quy đổi ~40.000đ/h") && h.Contains("160.000đ/ca"));
    }

    [Fact]
    public void Calculate_WithProjectSalaryType_ShouldAssignMaxSalaryScoreWithoutHourlyPenalty()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(21.0285, 105.8542);
        var projectFee = 2500000m;

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: projectFee,
            expectedSalaryMin: 30000m,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            salaryType: Enums.SalaryType.Project,
            originalSalary: projectFee
        );

        // Assert
        Assert.Equal(0.85, explanation.SalaryScore);
        Assert.Contains(explanation.Highlights, h => h.Contains("Thù lao dự án trọn gói 2.500.000đ"));
    }

    [Fact]
    public void Calculate_WhenRemote_ShouldExcludeDistanceFromWeightedAverage()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var seekerLoc = new GeoLocation(21.0285, 105.8542);
        var jobLoc = new GeoLocation(10.7769, 106.7009); // >1000km away, ignored for Remote

        // Act: equal weights (1,1,1,1), schedule=1.0, salary=0.70 (negotiable project), category=0.0 (mismatch)
        // Remote removes distance from denominator -> active = {schedule, salary, category} => (1.0 + 0.70 + 0.0) / 3 = 0.5667
        var explanation = calculator.Calculate(
            seekerLocation: seekerLoc,
            jobLocation: jobLoc,
            actualSalaryPerHour: 0m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            salaryType: Enums.SalaryType.Project,
            originalSalary: 0m,
            isRemote: true,
            isFlexibleSchedule: false
        );

        // Assert
        Assert.Equal(Math.Round((1.0 + 0.70 + 0.0) / 3.0, 4), explanation.TotalScore);
    }

    [Fact]
    public void Calculate_WhenRemoteAndProjectDeadline_ShouldExcludeBothDistanceAndSchedule()
    {
        // Arrange
        var calculator = new MatchingScoreCalculator();
        var loc = new GeoLocation(21.0285, 105.8542);

        // Act: Remote + ProjectDeadline -> only salary (0.70) and category (0.0) participate => 0.70 / 2 = 0.35
        var nonMatching = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 0m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            salaryType: Enums.SalaryType.Project,
            originalSalary: 0m,
            isRemote: true,
            isFlexibleSchedule: true
        );

        // Matching category + paid project (0.85) -> (0.85 + 1.0) / 2 = 0.925
        var matching = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 2000000m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: true,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            salaryType: Enums.SalaryType.Project,
            originalSalary: 2000000m,
            isRemote: true,
            isFlexibleSchedule: true
        );

        // Assert
        Assert.Equal(0.35, nonMatching.TotalScore);
        Assert.Equal(0.925, matching.TotalScore);
    }

    [Fact]
    public void Calculate_WhenOnlyExcludedCriteriaHaveWeight_ShouldFallbackToRemainingApplicableCriteria()
    {
        // Arrange: user set weightDistance = 5, all others = 0; job is Remote + ProjectDeadline
        var calculator = new MatchingScoreCalculator();
        var loc = new GeoLocation(21.0285, 105.8542);

        // Act: excluded weightDistance leaves totalWeight == 0 -> fallback equal weights on {salary=1.0, category=0.0} => 0.5
        var explanation = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 35000m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            weightDistance: 5.0,
            weightSalary: 0.0,
            weightCategory: 0.0,
            weightSchedule: 0.0,
            isRemote: true,
            isFlexibleSchedule: true
        );

        // Assert
        Assert.Equal(0.5, explanation.TotalScore);
        Assert.False(explanation.IsDistanceApplicable);
        Assert.False(explanation.IsScheduleApplicable);
        Assert.True(explanation.IsSalaryApplicable);
    }

    [Fact]
    public void Calculate_SubOneKmDistance_ShouldFormatHighlightInRoundedMeters()
    {
        // Arrange: ~150m apart
        var calculator = new MatchingScoreCalculator();
        var seeker = new GeoLocation(21.0124, 105.5253);
        var job = new GeoLocation(21.01375, 105.5253);

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: seeker,
            jobLocation: job,
            actualSalaryPerHour: 45000m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: true,
            availabilityRatio: 1.0
        );

        // Assert
        Assert.True(explanation.IsDistanceApplicable);
        Assert.True(explanation.IsScheduleApplicable);
        Assert.True(explanation.IsSalaryApplicable);
        Assert.Contains(explanation.Highlights, h => h == "Gần bạn (150 m)");
        Assert.Equal("150 m", MatchingScoreCalculator.FormatDistanceVi(0.15));
        Assert.Equal("30 m", MatchingScoreCalculator.FormatDistanceVi(0.03));
        Assert.Equal("1.9 km", MatchingScoreCalculator.FormatDistanceVi(1.9));
    }

    [Fact]
    public void Calculate_WhenNoPreferredCategories_ShouldExcludeCategoryFromWeightedAverage()
    {
        // Arrange: seeker has NOT selected any preferred categories (hasPreferredCategories = false)
        var calculator = new MatchingScoreCalculator();
        var loc = new GeoLocation(21.0285, 105.8542);

        // Act: distance=1.0, salary=1.0, schedule=1.0, category not configured -> should score 1.0 (NOT penalized to 0.75)
        var explanation = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 35000m,
            expectedSalaryMin: 25000m,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            hasPreferredCategories: false
        );

        // Assert
        Assert.False(explanation.IsCategoryApplicable);
        Assert.Equal(1.0, explanation.TotalScore);
        Assert.DoesNotContain(explanation.Highlights, h => h.Contains("Đúng ngành nghề"));
    }

    [Fact]
    public void Calculate_WhenSeekerLocationMissing_ShouldExcludeDistanceAndFlagMissingLocation()
    {
        // Arrange: seeker has no location on profile
        var calculator = new MatchingScoreCalculator();
        var emptyLoc = new GeoLocation(0, 0);

        // Act: salary=1.0 (30k >= 25k), category=1.0, schedule=0.5 -> (1.0 + 1.0 + 0.5) / 3 = 0.8333
        var explanation = calculator.Calculate(
            seekerLocation: emptyLoc,
            jobLocation: emptyLoc,
            actualSalaryPerHour: 30000m,
            expectedSalaryMin: 25000m,
            isMatchingCategory: true,
            availabilityRatio: 0.5,
            weightDistance: 2.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 1.0,
            hasLocationInfo: false,
            hasPreferredCategories: true,
            isSeekerLocationMissing: true
        );

        // Assert
        Assert.False(explanation.IsDistanceApplicable);
        Assert.True(explanation.IsSeekerLocationMissing);
        Assert.Equal(Math.Round((1.0 + 1.0 + 0.5) / 3.0, 4), explanation.TotalScore);
    }

    [Fact]
    public void Calculate_WhenAllFourCriteriaNonApplicable_ShouldReturnNeutralScoreWithoutNaN()
    {
        // Arrange: Remote + ProjectDeadline + Hourly without expectedSalaryMin + no preferred categories
        var calculator = new MatchingScoreCalculator();
        var loc = new GeoLocation(0, 0);

        // Act
        var explanation = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 30000m,
            expectedSalaryMin: null,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            salaryType: Enums.SalaryType.Hourly,
            isRemote: true,
            isFlexibleSchedule: true,
            hasLocationInfo: false,
            hasPreferredCategories: false,
            isSeekerLocationMissing: true
        );

        // Assert
        Assert.False(double.IsNaN(explanation.TotalScore));
        Assert.Equal(0.75, explanation.TotalScore);
        Assert.False(explanation.IsDistanceApplicable);
        Assert.False(explanation.IsScheduleApplicable);
        Assert.False(explanation.IsSalaryApplicable);
        Assert.False(explanation.IsCategoryApplicable);
        Assert.True(explanation.IsSeekerLocationMissing);
    }

    [Fact]
    public void Calculate_WhenSeekerScheduleNotConfigured_ShouldExcludeScheduleAndOmitScheduleHighlight()
    {
        // Arrange: distance=1.0, salary=0.5, schedule not configured (weightSchedule=2.0 should be ignored)
        var calculator = new MatchingScoreCalculator();
        var loc = new GeoLocation(21.0285, 105.8542);

        // Act: active = {distance=1.0, salary=0.5} => 0.75
        var explanation = calculator.Calculate(
            seekerLocation: loc,
            jobLocation: loc,
            actualSalaryPerHour: 15000m,
            expectedSalaryMin: 30000m,
            isMatchingCategory: false,
            availabilityRatio: 1.0,
            weightDistance: 1.0,
            weightSalary: 1.0,
            weightCategory: 1.0,
            weightSchedule: 2.0,
            hasPreferredCategories: false,
            hasConfiguredSchedule: false,
            isSeekerScheduleMissing: true
        );

        // Assert
        Assert.False(explanation.IsScheduleApplicable);
        Assert.True(explanation.IsSeekerScheduleMissing);
        Assert.Equal(0.75, explanation.TotalScore);
        Assert.DoesNotContain(explanation.Highlights, h => h.Contains("lịch nhận việc"));
    }
}
