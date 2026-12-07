namespace CampusJob.Domain.Entities;

public sealed record CandidateScoringSettings(
    int RequiredWeight = 2,
    int PreferredWeight = 1,
    int PriorityReviewThreshold = 70,
    bool EnforceRequiredCriteria = true,
    int GeneralCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold)
{
    public const int SingletonId = 1;
    public const int DefaultGeneralCriterionPassThreshold = 60;
    public static CandidateScoringSettings Default { get; } = new();

    public int Id { get; init; } = SingletonId;

    public int GetWeight(bool isRequired) => isRequired ? RequiredWeight : PreferredWeight;
}
