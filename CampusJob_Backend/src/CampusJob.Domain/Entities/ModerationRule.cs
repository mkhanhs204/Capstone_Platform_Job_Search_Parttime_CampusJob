using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to moderation_rules.</summary>
public class ModerationRule : BaseEntity<long>
{
    public string RuleName { get; set; } = string.Empty;
    public ModerationRuleRuleScope RuleScope { get; set; } = ModerationRuleRuleScope.All;
    public string? Pattern { get; set; }
    public decimal ConfidenceThreshold { get; set; } = 80.00m;
    public ModerationRuleModerationAction ModerationAction { get; set; } = ModerationRuleModerationAction.PendingReview;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
