using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs;

internal static class JobAiModeration
{
    public static AnalyzeJobCommand CreateCommand(
        Job job,
        IReadOnlyList<AiModerationImage>? images = null) => new()
    {
        Title = job.Title,
        Description = job.Description,
        Requirements = job.Requirements,
        Address = job.Address,
        Salary = job.Salary,
        CoverImageUrl = job.CoverImageUrl,
        Images = images,
        CandidateCriteria = job.JobCandidateCriteria.Select(criterion => new AnalyzeJobCriterionInput(
            criterion.CriterionName,
            criterion.CriterionValue,
            criterion.IsRequired)).ToArray()
    };

    public static string? ExtractSummary(string? aiModerationResultJson)
    {
        if (string.IsNullOrWhiteSpace(aiModerationResultJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(aiModerationResultJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var propertyName in new[] { "Summary", "summary", "Reason", "reason" })
            {
                if (root.TryGetProperty(propertyName, out var element) && element.ValueKind == JsonValueKind.String)
                {
                    var value = element.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }
        }
        catch
        {
            // Ignore malformed JSON
        }

        return null;
    }

    public static void HoldPendingCoverModeration(Job job)
    {
        job.AiModerationStatus = JobAiModerationStatus.Pending;
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        job.AiConfidenceScore = null;
        job.IsHidden = true;
        job.AiModerationResultJson = JsonSerializer.Serialize(new
        {
            Status = AiAnalysisStatus.Success,
            Findings = Array.Empty<AiFinding>(),
            Summary = "Tin đang được giữ lại để AI kiểm duyệt đồng thời nội dung và ảnh bìa trước khi hiển thị công khai."
        });
    }

    public static void HoldModerationUnavailableForManager(Job job, string reason, string? errorCode = null)
    {
        job.AiModerationStatus = JobAiModerationStatus.Pending;
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        job.AiConfidenceScore = null;
        job.IsHidden = true;
        job.AiModerationResultJson = JsonSerializer.Serialize(new
        {
            Status = AiAnalysisStatus.Failed,
            Findings = Array.Empty<AiFinding>(),
            Summary = reason,
            ErrorCode = errorCode
        });
    }

    public static async Task ApplyResultAsync(
        Job job,
        AiModerationResult analysis,
        IContentModerationPolicyRepository? policies,
        CancellationToken cancellationToken,
        bool clearPendingHoldOnClean = false,
        bool convertBlockedToFlagged = false,
        bool hideOnFindings = false)
    {
        var isBlockedSafety = convertBlockedToFlagged && analysis.Status == AiAnalysisStatus.Blocked;
        if (isBlockedSafety)
        {
            var blockedReason = string.IsNullOrWhiteSpace(analysis.Summary)
                ? "Bộ lọc an toàn AI đã chặn nội dung hoặc ảnh bìa."
                : $"Bộ lọc an toàn AI đã chặn nội dung hoặc ảnh bìa ({analysis.Summary}).";
            analysis = new AiModerationResult(
                AiAnalysisStatus.Success,
                [new AiFinding("DANGEROUS", 95m, blockedReason)],
                "Nội dung hoặc ảnh bìa bị AI gắn cờ không an toàn — tin được giữ lại để Quản lý duyệt hoặc từ chối.");
        }

        if (analysis.Status != AiAnalysisStatus.Success)
            throw new AppException(ErrorCode.AiModerationUnavailable);

        var rules = policies is null
            ? Array.Empty<ModerationRule>()
            : (await policies.GetActiveAsync(ModerationRuleRuleScope.Job, cancellationToken))
                .Where(rule => rule.IsActive && rule.RuleScope is ModerationRuleRuleScope.Job or ModerationRuleRuleScope.All)
                .ToArray();
        var matchedRules = analysis.MatchRules(rules);
        if (analysis.GetAccountWarning(matchedRules) is { } warning)
            job.AddDomainEvent(warning);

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

        if (hasFindings)
        {
            job.IsHidden = job.IsHidden || hideOnFindings || isBlockedSafety || matchedRules.Any(rule => rule.ModerationAction == ModerationRuleModerationAction.Hide);
        }
        else if (clearPendingHoldOnClean)
        {
            job.IsHidden = false;
        }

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
