namespace CampusJob.Domain.Rules;

public sealed record FeaturedJobScoringWeights(
    double BaseScore = 1.0,
    double UrgentBonus = 30.0,
    double ApplicationWeight = 5.0,
    double SaveWeight = 3.0,
    double ViewWeight = 0.5,
    double Gravity = 1.5,
    double AgeOffsetHours = 2.0,
    double FullyBookedFactor = 0.3,
    double UnverifiedRecruiterFactor = 0.6,
    double ConfirmedReportPenalty = 0.2,
    double PendingReportPenalty = 0.05,
    double MinTrustFactor = 0.5);

public sealed record FeaturedJobScoringInput(
    bool Urgent,
    DateTime CreatedAtUtc,
    int ValidApplicationCount,
    int SaveCount,
    int ViewCount,
    bool HasAvailableShift,
    bool RecruiterIsVerified,
    int ConfirmedReportCount,
    int PendingReportCount);

public static class FeaturedJobScoring
{
    public static double Compute(FeaturedJobScoringInput input, DateTime nowUtc, FeaturedJobScoringWeights w)
    {
        var baseScore = w.BaseScore + (input.Urgent ? w.UrgentBonus : 0);
        var engagement = w.ApplicationWeight * Math.Max(0, input.ValidApplicationCount)
                       + w.SaveWeight * Math.Max(0, input.SaveCount)
                       + w.ViewWeight * Math.Max(0, input.ViewCount);

        var ageHours = Math.Max(0, (nowUtc - input.CreatedAtUtc).TotalHours);
        var decay = Math.Pow(ageHours + w.AgeOffsetHours, w.Gravity);

        var availability = input.HasAvailableShift ? 1.0 : w.FullyBookedFactor;
        var verified = input.RecruiterIsVerified ? 1.0 : w.UnverifiedRecruiterFactor;
        var trust = Math.Max(
            w.MinTrustFactor,
            1.0 - w.ConfirmedReportPenalty * Math.Max(0, input.ConfirmedReportCount)
                - w.PendingReportPenalty * Math.Max(0, input.PendingReportCount));

        return Math.Round(availability * verified * trust * (baseScore + engagement) / decay, 6);
    }
}
