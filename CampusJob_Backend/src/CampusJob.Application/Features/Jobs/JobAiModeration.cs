using System.Text.Json;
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

    public static void ApplyResult(Job job, AiModerationResult analysis)
    {
        if (analysis.Status != AiAnalysisStatus.Success)
            throw new AppException(ErrorCode.AiModerationUnavailable);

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
        job.AiModerationResultJson = JsonSerializer.Serialize(analysis);
    }
}
