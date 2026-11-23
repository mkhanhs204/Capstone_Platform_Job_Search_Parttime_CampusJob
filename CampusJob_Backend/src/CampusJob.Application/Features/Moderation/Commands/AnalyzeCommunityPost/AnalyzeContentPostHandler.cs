using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost
{
    public class AnalyzeContentPostHandler(IAIClient aiClient, IContentModerationPolicyRepository? policies = null)
    {
        public async Task<PostModerationDecision> HandleAsync(PostType type, string content, CancellationToken cancellationToken = default)
        {
            var rules = policies is null
                ? Array.Empty<CampusJob.Domain.Entities.ModerationRule>()
                : (await policies.GetActiveAsync(ModerationRuleRuleScope.Post, cancellationToken))
                    .Where(rule => rule.IsActive && rule.RuleScope is ModerationRuleRuleScope.Post or ModerationRuleRuleScope.All).ToArray();
            if (rules.Length == 0)
                return new(PostModerationStatus.NotAnalyzed, null, null, Array.Empty<long>());
            var input = JsonSerializer.Serialize(new
            {
                postType = type.ToString(),
                content
            });

            AiModerationResult analysis;
            try
            {
                analysis = await aiClient.ModerateContentAsync("POST", input, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException)
            {
                throw new AppException(ErrorCode.AiModerationUnavailable);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new AppException(ErrorCode.AiModerationUnavailable);
            }

            if (analysis.Status != AiAnalysisStatus.Success)
            {
                throw new AppException(
                    ErrorCode.AiModerationUnavailable);
            }

            var matched = rules.Where(rule => analysis.Findings.Any(finding => finding.Confidence >= rule.ConfidenceThreshold)).ToArray();
            var status = matched.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.Hide) ? PostModerationStatus.Hidden
                : matched.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.PendingReview) ? PostModerationStatus.PendingReview
                : matched.Length > 0 ? PostModerationStatus.Flagged : PostModerationStatus.Passed;
            var confidence = analysis.Findings.Count == 0 ? (decimal?)null : analysis.Findings.Max(finding => finding.Confidence);
            var json = JsonSerializer.Serialize(new
            {
                analyzedAtUtc = DateTime.UtcNow, analysis.Status, analysis.Summary, analysis.Findings,
                matchedRules = matched.Select(rule => new { rule.Id, rule.RuleName, rule.RuleScope, rule.ConfidenceThreshold, rule.ModerationAction, rule.UpdatedAtUtc })
            });
            return new(status, confidence, json, matched.Select(rule => rule.Id).ToArray());
        }
    }
}
