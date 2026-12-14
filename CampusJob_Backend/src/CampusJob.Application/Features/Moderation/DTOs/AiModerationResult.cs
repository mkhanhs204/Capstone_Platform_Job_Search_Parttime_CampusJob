using System;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;

namespace CampusJob.Application.Features.Moderation.DTOs
{
    public sealed record AiModerationResult(AiAnalysisStatus Status, IReadOnlyList<AiFinding> Findings, string Summary)
    {
        // A failed image download may require review, but is not evidence for an account warning.
        public ModerationRule[] MatchRules(IEnumerable<ModerationRule> rules) =>
            rules.Where(rule => Findings.Any(finding =>
                finding.Confidence >= rule.ConfidenceThreshold &&
                (!finding.IsTechnicalFallback || rule.ModerationAction != ModerationRuleModerationAction.Flag)))
                .ToArray();

        public AiModerationWarning? GetAccountWarning(IEnumerable<ModerationRule> matchedRules)
        {
            var flags = matchedRules.Where(r => r.ModerationAction == ModerationRuleModerationAction.Flag).ToArray();
            if (flags.Length == 0 || Status != AiAnalysisStatus.Success)
                return null;

            var reason = string.IsNullOrWhiteSpace(Summary) ? flags[0].RuleName : Summary.Trim();
            return new AiModerationWarning(reason, flags.Select(r => r.Id).ToArray(), DateTime.UtcNow);
        }
    }
}
