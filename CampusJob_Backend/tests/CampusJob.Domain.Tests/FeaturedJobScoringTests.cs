using CampusJob.Domain.Rules;
using Xunit;

namespace CampusJob.Domain.Tests;

public class FeaturedJobScoringTests
{
    private static readonly FeaturedJobScoringWeights DefaultWeights = new();
    private static readonly DateTime NowUtc = new(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Compute_ShouldMatchExampleT1_UrgentNewAndVerifiedWithAvailableShift()
    {
        var input = new FeaturedJobScoringInput(
            Urgent: true,
            CreatedAtUtc: NowUtc.AddHours(-2),
            ValidApplicationCount: 5,
            SaveCount: 3,
            ViewCount: 40,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var score = FeaturedJobScoring.Compute(input, NowUtc, DefaultWeights);

        Assert.Equal(10.625, score);
    }

    [Fact]
    public void Compute_ShouldMatchExampleT2_UnverifiedRecruiterReceivesPenalty()
    {
        var input = new FeaturedJobScoringInput(
            Urgent: true,
            CreatedAtUtc: NowUtc.AddHours(-4),
            ValidApplicationCount: 3,
            SaveCount: 2,
            ViewCount: 30,
            HasAvailableShift: true,
            RecruiterIsVerified: false,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var score = FeaturedJobScoring.Compute(input, NowUtc, DefaultWeights);

        Assert.Equal(2.735264, score, precision: 5);
    }

    [Fact]
    public void Compute_ShouldMatchExampleT4_ConfirmedReportsReduceTrustFactor()
    {
        var input = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(-6),
            ValidApplicationCount: 6,
            SaveCount: 4,
            ViewCount: 50,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 2,
            PendingReportCount: 0);

        var score = FeaturedJobScoring.Compute(input, NowUtc, DefaultWeights);

        Assert.Equal(1.803121, score, precision: 5);
    }

    [Fact]
    public void Compute_ShouldMatchExampleT5_FullyBookedJobReceivesAvailabilityPenalty()
    {
        var input = new FeaturedJobScoringInput(
            Urgent: true,
            CreatedAtUtc: NowUtc.AddHours(-3),
            ValidApplicationCount: 2,
            SaveCount: 0,
            ViewCount: 20,
            HasAvailableShift: false,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var score = FeaturedJobScoring.Compute(input, NowUtc, DefaultWeights);

        Assert.Equal(1.368474, score, precision: 5);
    }

    [Fact]
    public void Compute_ShouldMatchExampleT7_OlderHighEngagementJobDecaysOverTime()
    {
        var input = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(-48),
            ValidApplicationCount: 15,
            SaveCount: 10,
            ViewCount: 200,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var score = FeaturedJobScoring.Compute(input, NowUtc, DefaultWeights);

        Assert.Equal(0.582656, score, precision: 5);
    }

    [Fact]
    public void Compute_ShouldClampTrustFactorAtMinTrustFactor_WhenManyReportsExist()
    {
        var zeroReportInput = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(-2),
            ValidApplicationCount: 4,
            SaveCount: 0,
            ViewCount: 0,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var tenReportInput = zeroReportInput with { ConfirmedReportCount = 10, PendingReportCount = 10 };

        var fullScore = FeaturedJobScoring.Compute(zeroReportInput, NowUtc, DefaultWeights);
        var clampedScore = FeaturedJobScoring.Compute(tenReportInput, NowUtc, DefaultWeights);

        Assert.True(clampedScore > 0);
        Assert.Equal(Math.Round(fullScore * DefaultWeights.MinTrustFactor, 6), clampedScore, precision: 5);
    }

    [Fact]
    public void Compute_ShouldClampAgeToZero_WhenCreatedAtUtcIsInFuture()
    {
        var futureInput = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(2),
            ValidApplicationCount: 2,
            SaveCount: 1,
            ViewCount: 10,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        var zeroAgeInput = futureInput with { CreatedAtUtc = NowUtc };

        var futureScore = FeaturedJobScoring.Compute(futureInput, NowUtc, DefaultWeights);
        var zeroAgeScore = FeaturedJobScoring.Compute(zeroAgeInput, NowUtc, DefaultWeights);

        Assert.Equal(zeroAgeScore, futureScore);
    }

    [Fact]
    public void Compute_ShouldClampNegativeCountsToZero()
    {
        var negativeInput = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(-2),
            ValidApplicationCount: -5,
            SaveCount: -3,
            ViewCount: -10,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: -2,
            PendingReportCount: -4);

        var zeroInput = new FeaturedJobScoringInput(
            Urgent: false,
            CreatedAtUtc: NowUtc.AddHours(-2),
            ValidApplicationCount: 0,
            SaveCount: 0,
            ViewCount: 0,
            HasAvailableShift: true,
            RecruiterIsVerified: true,
            ConfirmedReportCount: 0,
            PendingReportCount: 0);

        Assert.Equal(
            FeaturedJobScoring.Compute(zeroInput, NowUtc, DefaultWeights),
            FeaturedJobScoring.Compute(negativeInput, NowUtc, DefaultWeights));
    }

    [Fact]
    public void Compute_OlderJobShouldScoreLowerThanNewerJobWithSameEngagement()
    {
        var newer = new FeaturedJobScoringInput(false, NowUtc.AddHours(-2), 5, 3, 20, true, true, 0, 0);
        var older = newer with { CreatedAtUtc = NowUtc.AddHours(-24) };

        Assert.True(FeaturedJobScoring.Compute(newer, NowUtc, DefaultWeights) >
                    FeaturedJobScoring.Compute(older, NowUtc, DefaultWeights));
    }

    [Fact]
    public void Compute_MoreApplicationsShouldScoreHigherAtSameAge()
    {
        var fewerApps = new FeaturedJobScoringInput(false, NowUtc.AddHours(-4), 2, 1, 10, true, true, 0, 0);
        var moreApps = fewerApps with { ValidApplicationCount = 6 };

        Assert.True(FeaturedJobScoring.Compute(moreApps, NowUtc, DefaultWeights) >
                    FeaturedJobScoring.Compute(fewerApps, NowUtc, DefaultWeights));
    }
}
