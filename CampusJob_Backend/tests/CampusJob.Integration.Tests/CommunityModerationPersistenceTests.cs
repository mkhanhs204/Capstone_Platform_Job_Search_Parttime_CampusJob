using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CampusJob.Integration.Tests;

public sealed class CommunityModerationPersistenceTests
{
    [Fact]
    public async Task ReaderUsesActivePostAndAllPoliciesAndReflectsDatabaseUpdates()
    {
        await using var db = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.ModerationRules.AddRange(
            new() { Id = 1, RuleScope = ModerationRuleRuleScope.Post },
            new() { Id = 2, RuleScope = ModerationRuleRuleScope.All },
            new() { Id = 3, RuleScope = ModerationRuleRuleScope.Post, IsActive = false },
            new() { Id = 4, RuleScope = ModerationRuleRuleScope.Comment },
            new() { Id = 5, RuleScope = ModerationRuleRuleScope.Review },
            new() { Id = 6, RuleScope = ModerationRuleRuleScope.Job });
        await db.SaveChangesAsync();
        var reader = new ContentModerationPolicyRepository(db);
        Assert.Equal(new long[] { 1, 2 }, (await reader.GetActiveAsync(ModerationRuleRuleScope.Post)).Select(rule => rule.Id));
        var rule = await db.ModerationRules.SingleAsync(rule => rule.Id == 1);
        rule.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal(2, Assert.Single(await reader.GetActiveAsync(ModerationRuleRuleScope.Post)).Id);
    }

    [Fact]
    public void ExplicitZeroValuesAreSentToMySqlInsteadOfUsingDatabaseDefaults()
    {
        using var db = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=model_only;User ID=unused", new MySqlServerVersion(new Version(8, 0, 21)), options => options.UseNetTopologySuite()).Options);
        var policy = db.Model.FindEntityType(typeof(ModerationRule))!;
        foreach (var property in new[] { nameof(ModerationRule.ModerationAction), nameof(ModerationRule.RuleScope), nameof(ModerationRule.ConfidenceThreshold) })
            Assert.Equal(ValueGenerated.Never, policy.FindProperty(property)!.ValueGenerated);
    }

    [Fact]
    public async Task SummaryIncludesPersistedCommunityVerdictsAndAutomatedEvents()
    {
        await using var db = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var now = DateTime.UtcNow;
        db.Posts.AddRange(
            new() { Id = 1, ModerationStatus = PostModerationStatus.Flagged, AiConfidenceScore = 70 },
            new() { Id = 2, ModerationStatus = PostModerationStatus.PendingReview, AiConfidenceScore = 95, IsHidden = true },
            new() { Id = 3, ModerationStatus = PostModerationStatus.Hidden, AiConfidenceScore = 99, IsHidden = true },
            new() { Id = 4, ModerationStatus = PostModerationStatus.Passed });
        db.SystemLogs.Add(new() { EventType = "COMMUNITY_POST_FLAGGED", CreatedAtUtc = now.AddMinutes(-1), Message = "Auto moderation" });
        await db.SaveChangesAsync();
        var result = await new AIModerationPolicyRepository(db).GetSummaryAsync(now);
        Assert.Equal(3, result.FlaggedContent);
        Assert.Equal(1, result.PendingContent);
        Assert.Equal(1, result.HighConfidencePending);
        Assert.Equal(1, result.ActionsLast7Days);
    }
}
