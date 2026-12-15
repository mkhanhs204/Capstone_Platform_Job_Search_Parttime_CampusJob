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
        Assert.Equal(confidence >= 65, decision.Warning is not null);
        Assert.Equal(confidence >= 65 ? 1 : 0, post.DomainEvents.Count);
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

    [Fact]
    public async Task AttachedRemoteImagesAreFetchedAndModeratedWithPostText()
    {
        var fixture = new Fixture { Confidence = 92m };
        var fetcher = new StubImageFetcher(new AiModerationImage([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], "image/png"));
        const string html = """<p>Chia sẻ kinh nghiệm</p><p><img src="https://res.cloudinary.com/demo/image/upload/v1/post1.png" alt="Ảnh" /></p>""";

        var decision = await new AnalyzeContentPostHandler(fixture, fixture, fetcher)
            .HandleAsync(PostType.Experience, html);

        Assert.Equal(PostModerationStatus.PendingReview, decision.Status);
        Assert.Equal(["https://res.cloudinary.com/demo/image/upload/v1/post1.png"], fetcher.FetchedUrls);
        Assert.NotNull(fixture.LastImages);
        var image = Assert.Single(fixture.LastImages!);
        Assert.Equal("image/png", image.MimeType);
    }

    [Fact]
    public async Task BlockedImageAnalysisConvertsToHighConfidenceFindingAndHidesPost()
    {
        var fixture = new Fixture { Blocked = true };
        fixture.Rules.Single(r => r.Id == 3).ConfidenceThreshold = 90m;
        var fetcher = new StubImageFetcher(new AiModerationImage([0xFF, 0xD8, 0xFF, 0xE0], "image/jpeg"));
        const string html = """<p>Bài viết kèm ảnh</p><img src="https://res.cloudinary.com/demo/image/upload/v1/bad.jpg" />""";

        var decision = await new AnalyzeContentPostHandler(fixture, fixture, fetcher)
            .HandleAsync(PostType.Tip, html);

        Assert.Equal(PostModerationStatus.Hidden, decision.Status);
        Assert.Equal(95m, decision.Confidence);
        Assert.Contains("DANGEROUS", decision.ResultJson);
    }

    [Fact]
    public async Task UnreadableAttachedImageFailsClosedToPendingReview()
    {
        var fixture = new Fixture { Clean = true };
        var fetcher = new StubImageFetcher(null);
        const string html = """<p>Nội dung văn bản bình thường</p><img src="https://res.cloudinary.com/demo/image/upload/v1/missing.jpg" />""";

        var decision = await new AnalyzeContentPostHandler(fixture, fixture, fetcher)
            .HandleAsync(PostType.Experience, html);

        Assert.Equal(PostModerationStatus.PendingReview, decision.Status);
        using var doc = System.Text.Json.JsonDocument.Parse(decision.ResultJson!);
        var evidence = doc.RootElement.GetProperty("Findings")[0].GetProperty("Evidence").GetString();
        Assert.Null(decision.Warning);
        Assert.Contains("Không thể tải hình ảnh đính kèm", evidence);
    }

    [Fact]
    public async Task InlineBase64ImageIsDecodedAndPassedToAiModeration()
    {
        var fixture = new Fixture { Clean = true };
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };
        var dataUri = $"data:image/png;base64,{Convert.ToBase64String(pngBytes)}";
        var html = $"""<p>Ảnh đính kèm</p><img src="{dataUri}" />""";

        var decision = await new AnalyzeContentPostHandler(fixture, fixture)
            .HandleAsync(PostType.Tip, html);

        Assert.Equal(PostModerationStatus.Passed, decision.Status);
        Assert.NotNull(fixture.LastImages);
        var image = Assert.Single(fixture.LastImages!);
        Assert.Equal("image/png", image.MimeType);
        Assert.Equal(pngBytes, image.Content);
    }

    [Fact]
    public void PostItemDtoExtractsImageUrlsFromHtmlContent()
    {
        var dto = new CampusJob.Application.Features.Community.DTOs.PostItemDto
        {
            Content = """<p>Hello</p><img src="https://res.cloudinary.com/demo/a.jpg" /><img src="https://res.cloudinary.com/demo/b.png" />"""
        };

        Assert.Equal("https://res.cloudinary.com/demo/a.jpg", dto.ImageUrl);
        Assert.Equal(
            ["https://res.cloudinary.com/demo/a.jpg", "https://res.cloudinary.com/demo/b.png"],
            dto.ImageUrls);
    }

    private sealed class StubImageFetcher(AiModerationImage? imageToReturn) : IModerationImageFetcher
    {
        public List<string> FetchedUrls { get; } = [];

        public Task<AiModerationImage?> FetchAsync(string imageUrl, CancellationToken cancellationToken = default)
        {
            FetchedUrls.Add(imageUrl);
            return Task.FromResult(imageToReturn);
        }
    }

    private sealed class Fixture : IAIClient, IContentModerationPolicyRepository
    {
        public decimal Confidence { get; init; } = 90;
        public bool Clean { get; init; }
        public bool Blocked { get; init; }
        public int Calls { get; private set; }
        public IReadOnlyList<AiModerationImage>? LastImages { get; private set; }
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
            => ModerateContentAsync(contentType, text, null, cancellationToken);
        public Task<AiModerationResult> ModerateContentAsync(
            string contentType,
            string text,
            IReadOnlyList<AiModerationImage>? images,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastImages = images;
            if (Blocked)
                return Task.FromResult(new AiModerationResult(AiAnalysisStatus.Blocked, [], "SAFETY"));
            return Task.FromResult(new AiModerationResult(AiAnalysisStatus.Success,
                Clean ? [] : [new("MISLEADING_RECRUITMENT", Confidence, "Test content")], "Analysis"));
        }
        public Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
