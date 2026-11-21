using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs;

internal static class JobAiModeration
{
    public static AnalyzeJobCommand CreateCommand(Job job) => new()
    {
        Title = job.Title,
        Description = job.Description,
        Requirements = job.Requirements,
        Address = job.Address,
        Salary = job.Salary,
        CandidateCriteria = job.JobCandidateCriteria.Select(criterion => new AnalyzeJobCriterionInput(
            criterion.CriterionName,
            criterion.CriterionValue,
            criterion.IsRequired)).ToArray()
    };

    public static async Task ApplyResultAsync(
        Job job,
        AiModerationResult analysis,
        IContentModerationPolicyRepository? policies,
        CancellationToken cancellationToken)
    {
        if (analysis.Status != AiAnalysisStatus.Success)
            throw new AppException(ErrorCode.AiModerationUnavailable);

        var rules = policies is null
            ? Array.Empty<ModerationRule>()
            : (await policies.GetActiveAsync(ModerationRuleRuleScope.Job, cancellationToken))
                .Where(rule => rule.IsActive && rule.RuleScope is ModerationRuleRuleScope.Job or ModerationRuleRuleScope.All)
                .ToArray();
        var matchedRules = rules.Where(rule => analysis.Findings.Any(
            finding => finding.Confidence >= rule.ConfidenceThreshold)).ToArray();

        var hasFindings = analysis.Findings.Count > 0;
        job.AiModerationStatus = hasFindings
            ? JobAiModerationStatus.Flagged
            : JobAiModerationStatus.Approved;
        job.ManagerModerationStatus = hasFindings
            ? JobManagerModerationStatus.Pending
            : JobManagerModerationStatus.NotRequired;
        job.AiConfidenceScore = hasFindings
            ? analysis.Findings.Max(finding => finding.Confidence)
            : null;
        job.IsHidden = job.IsHidden || matchedRules.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.Hide);
        job.AiModerationResultJson = JsonSerializer.Serialize(new
        {
            analysis.Status,
            analysis.Findings,
            analysis.Summary,
            matchedRules = matchedRules.Select(rule => new
            {
                rule.Id, rule.RuleName, rule.RuleScope, rule.ConfidenceThreshold,
                rule.ModerationAction, rule.UpdatedAtUtc
            })
        });
    }
}
