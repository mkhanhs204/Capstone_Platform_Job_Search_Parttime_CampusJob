using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Application.Tests;

public class CandidateScoringStrategyTests
{
    [Fact]
    public void AddApplication_RegistersAllBuiltInScoringStrategiesAndScorer()
    {
        using var services = new ServiceCollection().AddApplication().BuildServiceProvider();
        var registeredRules = services.GetServices<ICandidateCriterionScoringStrategy>()
            .Select(strategy => strategy.Rule).Order().ToArray();

        Assert.Equal(Enum.GetValues<CandidateCriterionScoringRule>(), registeredRules);
        var scorer = Assert.IsType<CandidateCriterionScorer>(services.GetRequiredService<ICandidateCriterionScorer>());
        var result = scorer.Score(
            new CandidateCriterionInput(1, "Tiếng Anh", "IELTS", true, CandidateCriterionScoringRule.EnglishProficiency),
            new CandidateCriterionEvaluation(1, CriteriaMatchStatus.Match, "IELTS 8.0.", 100m, CandidateIeltsBand: 8.0m),
            null);

        Assert.Equal(95.56m, result.MatchPercentage);
    }

    [Fact]
    public void Scorer_AllowsPluggingInCustomStrategyWithoutModifyingHandler()
    {
        var customStrategy = new StubCustomStrategy();
        var scorer = new CandidateCriterionScorer([new GeneralCriterionScoringStrategy(), customStrategy]);

        var scored = scorer.Score(
            new CandidateCriterionInput(10, "IELTS", ">= 6.5", true, CandidateCriterionScoringRule.EnglishProficiency),
            new CandidateCriterionEvaluation(10, CriteriaMatchStatus.Match, "Custom match.", 80m),
            null);

        Assert.Equal(99m, scored.MatchPercentage);
        Assert.Equal("Custom strategy applied", scored.AiReason);
    }

    [Fact]
    public void Scorer_FallsBackToGeneralStrategy_WhenRuleIsNotRegistered()
    {
        var scorer = new CandidateCriterionScorer([new GeneralCriterionScoringStrategy()]);

        var scored = scorer.Score(
            new CandidateCriterionInput(11, "Toán", ">= 8.0", true, CandidateCriterionScoringRule.MathExamScore),
            new CandidateCriterionEvaluation(11, CriteriaMatchStatus.Match, "Đạt yêu cầu.", 40m),
            null);

        Assert.Equal(CriteriaMatchStatus.NoMatch, scored.MatchStatus);
        Assert.Equal(40m, scored.MatchPercentage);
    }

    [Theory]
    [InlineData(CriteriaMatchStatus.Match, 59, 60, CriteriaMatchStatus.NoMatch, 59)]
    [InlineData(CriteriaMatchStatus.NoMatch, 60, 60, CriteriaMatchStatus.Match, 60)]
    [InlineData(CriteriaMatchStatus.NoMatch, 50, 10, CriteriaMatchStatus.Match, 50)]
    [InlineData(CriteriaMatchStatus.NoMatch, 0, 1, CriteriaMatchStatus.NoMatch, 0)]
    [InlineData(CriteriaMatchStatus.Match, 89, 100, CriteriaMatchStatus.NoMatch, 89)]
    [InlineData(CriteriaMatchStatus.Unknown, 70, 10, CriteriaMatchStatus.Unknown, 0)]
    public void GeneralStrategy_DeterminesMatchFromScoreAndThreshold(
        CriteriaMatchStatus status, int rawScore, int threshold, CriteriaMatchStatus expectedStatus, int expectedScore)
    {
        var strategy = new GeneralCriterionScoringStrategy();
        var result = strategy.Score(new CandidateScoringContext(
            new CandidateCriterionInput(1, "Kinh nghiệm", "Pha chế", true),
            new CandidateCriterionEvaluation(1, status, "Bằng chứng trong hồ sơ.", rawScore),
            null,
            threshold));

        Assert.Equal(expectedStatus, result.MatchStatus);
        Assert.Equal((decimal)expectedScore, result.MatchPercentage);
    }

    [Fact]
    public void GeneralStrategy_DoesNotAssignAScoreWhenTheProviderOmitsIt()
    {
        var scorer = new CandidateCriterionScorer([new GeneralCriterionScoringStrategy()]);
        var result = scorer.Score(
            new CandidateCriterionInput(1, "Kinh nghiệm", "Pha chế", true),
            new CandidateCriterionEvaluation(1, CriteriaMatchStatus.Match, "Có bằng chứng."),
            null,
            generalCriterionPassThreshold: 10);

        Assert.Equal(CriteriaMatchStatus.Unknown, result.MatchStatus);
        Assert.Equal(0m, result.MatchPercentage);
    }

    [Fact]
    public void TutorMathStrategy_UsesExplicitGradeIndependentlyOfGeneralThreshold()
    {
        var scorer = new CandidateCriterionScorer([new RequiredTutorMathScoringStrategy()]);
        var result = scorer.Score(
            new CandidateCriterionInput(1, "Nền tảng Toán", "Từ 8,0", true, CandidateCriterionScoringRule.RequiredTutorMath),
            new CandidateCriterionEvaluation(1, CriteriaMatchStatus.NoMatch, "Điểm Toán 8,8/10.", 40m, CandidateMathExamScore: 8.8m),
            null,
            generalCriterionPassThreshold: 90);

        Assert.Equal(CriteriaMatchStatus.Match, result.MatchStatus);
        Assert.Equal(88m, result.MatchPercentage);
    }

    private sealed class StubCustomStrategy : ICandidateCriterionScoringStrategy
    {
        public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.EnglishProficiency;

        public CandidateCriterionEvaluation Score(CandidateScoringContext context) =>
            context.Evaluation with { MatchPercentage = 99m, AiReason = "Custom strategy applied" };
    }
}
