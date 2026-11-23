using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;

public sealed class FeaturedJobScoringOptions
{
    public const string SectionName = "FeaturedJobScoring";

    // Vận hành
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 15;
    public int BatchSize { get; set; } = 500;
    public int MaxJobsPerRecruiter { get; set; } = 2;
    public int ViewDedupHours { get; set; } = 24;

    // Trọng số công thức
    public double BaseScore { get; set; } = 1.0;
    public double UrgentBonus { get; set; } = 30.0;
    public double ApplicationWeight { get; set; } = 5.0;
    public double SaveWeight { get; set; } = 3.0;
    public double ViewWeight { get; set; } = 0.5;
    public double Gravity { get; set; } = 1.5;
    public double AgeOffsetHours { get; set; } = 2.0;
    public double FullyBookedFactor { get; set; } = 0.3;
    public double UnverifiedRecruiterFactor { get; set; } = 0.6;
    public double ConfirmedReportPenalty { get; set; } = 0.2;
    public double PendingReportPenalty { get; set; } = 0.05;
    public double MinTrustFactor { get; set; } = 0.5;

    public FeaturedJobScoringWeights ToWeights() => new(
        BaseScore,
        UrgentBonus,
        ApplicationWeight,
        SaveWeight,
        ViewWeight,
        Gravity,
        AgeOffsetHours,
        FullyBookedFactor,
        UnverifiedRecruiterFactor,
        ConfirmedReportPenalty,
        PendingReportPenalty,
        MinTrustFactor);
}
