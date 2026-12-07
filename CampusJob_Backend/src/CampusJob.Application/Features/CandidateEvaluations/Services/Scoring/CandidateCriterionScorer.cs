using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

/// <summary>
/// Resolves and executes the registered <see cref="ICandidateCriterionScoringStrategy"/> for each rule.
/// </summary>
public sealed class CandidateCriterionScorer : ICandidateCriterionScorer
{
    private readonly IReadOnlyDictionary<CandidateCriterionScoringRule, ICandidateCriterionScoringStrategy> _strategies;
    private readonly ICandidateCriterionScoringStrategy _fallback;

    public CandidateCriterionScorer(IEnumerable<ICandidateCriterionScoringStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);

        var map = new Dictionary<CandidateCriterionScoringRule, ICandidateCriterionScoringStrategy>();
        foreach (var strategy in strategies)
            map[strategy.Rule] = strategy;

        _strategies = map;
        _fallback = map.GetValueOrDefault(CandidateCriterionScoringRule.General)
            ?? new GeneralCriterionScoringStrategy();
    }

    public CandidateCriterionEvaluation Score(
        CandidateCriterionInput criterion,
        CandidateCriterionEvaluation evaluation,
        CandidateTeachingSchedule? teachingSchedule,
        int generalCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold)
    {
        ArgumentNullException.ThrowIfNull(criterion);
        ArgumentNullException.ThrowIfNull(evaluation);

        var strategy = _strategies.GetValueOrDefault(criterion.ScoringRule, _fallback);
        return strategy.Score(new CandidateScoringContext(
            criterion, evaluation, teachingSchedule, generalCriterionPassThreshold));
    }
}
