using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public sealed class CommunityModerationPolicyTests
{
    [Theory]
    [InlineData(64.99, PostModerationStatus.Passed)]
    [InlineData(65, PostModerationStatus.Flagged)]
    [InlineData(84.99, PostModerationStatus.Flagged)]
    [InlineData(85, PostModerationStatus.PendingReview)]
    [InlineData(97.99, PostModerationStatus.PendingReview)]
    [InlineData(98, PostModerationStatus.Hidden)]
    public async Task UsesInclusiveThresholdAndStrongestMatchingAction(decimal confidence, PostModerationStatus expected)
    {
        var fixture = new Fixture { Confidence = confidence };
        var decision = await new AnalyzeContentPostHandler(fixture, fixture).HandleAsync(PostType.Tip, "Test content");
        var post = new Post();
        decision.ApplyTo(post);
        Assert.Equal(expected, post.ModerationStatus);
        Assert.Equal(expected is PostModerationStatus.Hidden or PostModerationStatus.PendingReview, post.IsHidden);
        Assert.Equal(confidence, post.AiConfidenceScore);
        Assert.DoesNotContain(4L, decision.RuleIds); // Disabled policy.
        Assert.DoesNotContain(5L, decision.RuleIds); // COMMENT policy.
        Assert.DoesNotContain(6L, decision.RuleIds); // JOB policy.
    }

    [Fact]
    public async Task RuleChangesAreReadOnEverySubmission()
    {
        var fixture = new Fixture { Confidence = 90m };
        var handler = new AnalyzeContentPostHandler(fixture, fixture);
        Assert.Equal(PostModerationStatus.PendingReview, (await handler.HandleAsync(PostType.Tip, "Content")).Status);
        fixture.Rules.Single(rule => rule.Id == 2).IsActive = false;
        Assert.Equal(PostModerationStatus.Flagged, (await handler.HandleAsync(PostType.Tip, "Content")).Status);
        fixture.Rules.Single(rule => rule.Id == 1).ConfidenceThreshold = 95;
        Assert.Equal(PostModerationStatus.Passed, (await handler.HandleAsync(PostType.Tip, "Content")).Status);
    }

    [Fact]
    public async Task NoActiveApplicableRulesDoesNotFabricateAnAnalysis()
    {
        var fixture = new Fixture();
        fixture.Rules.Clear();
        var decision = await new AnalyzeContentPostHandler(fixture, fixture).HandleAsync(PostType.Experience, "Content");
        Assert.Equal(PostModerationStatus.NotAnalyzed, decision.Status);
        Assert.Null(decision.ResultJson);
        Assert.Equal(0, fixture.Calls);
    }

    [Fact]
    public async Task CleanAnalysisPassesRegardlessOfThreshold()
    {
        var fixture = new Fixture { Clean = true };
        Assert.Equal(PostModerationStatus.Passed,
            (await new AnalyzeContentPostHandler(fixture, fixture).HandleAsync(PostType.Warning, "Cảnh báo lừa đảo")).Status);
    }

    [Theory]
    [InlineData(PostModerationStatus.Hidden)]
    [InlineData(PostModerationStatus.PendingReview)]
    public void EditingCleanContentNeverUnhidesRestrictedPost(PostModerationStatus original)
    {
        var post = new Post { IsHidden = true, ModerationStatus = original };
        new PostModerationDecision(PostModerationStatus.Passed, null, "{}", []).ApplyTo(post);
        Assert.True(post.IsHidden);
        Assert.Equal(original, post.ModerationStatus);
    }

    private sealed class Fixture : IAIClient, IContentModerationPolicyRepository
    {
        public decimal Confidence { get; init; } = 90;
        public bool Clean { get; init; }
        public int Calls { get; private set; }
        public List<ModerationRule> Rules { get; } =
        [
            new() { Id = 1, RuleScope = ModerationRuleRuleScope.All, ConfidenceThreshold = 65, ModerationAction = ModerationRuleModerationAction.Flag },
            new() { Id = 2, RuleScope = ModerationRuleRuleScope.Post, ConfidenceThreshold = 85, ModerationAction = ModerationRuleModerationAction.PendingReview },
            new() { Id = 3, RuleScope = ModerationRuleRuleScope.All, ConfidenceThreshold = 98, ModerationAction = ModerationRuleModerationAction.Hide },
            new() { Id = 4, IsActive = false, ConfidenceThreshold = 0, ModerationAction = ModerationRuleModerationAction.Hide },
            new() { Id = 5, RuleScope = ModerationRuleRuleScope.Comment, ConfidenceThreshold = 0, ModerationAction = ModerationRuleModerationAction.Hide },
            new() { Id = 6, RuleScope = ModerationRuleRuleScope.Job, ConfidenceThreshold = 0, ModerationAction = ModerationRuleModerationAction.Hide }
        ];
        public Task<IReadOnlyList<ModerationRule>> GetActiveAsync(ModerationRuleRuleScope scope, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ModerationRule>>(Rules);
        public Task<AiModerationResult> ModerateContentAsync(string contentType, string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new AiModerationResult(AiAnalysisStatus.Success,
                Clean ? [] : [new("MISLEADING_RECRUITMENT", Confidence, "Test content")], "Analysis"));
        }
        public Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
