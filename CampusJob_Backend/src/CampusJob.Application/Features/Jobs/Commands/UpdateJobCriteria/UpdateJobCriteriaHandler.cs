using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobCriteria;
using CampusJob.Application.Features.Moderation;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;

public class UpdateJobCriteriaHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UpdateJobCriteriaValidator _validator;
    private readonly AnalyzeJobHandler _analyzeJobHandler;
    private readonly IContentModerationPolicyRepository? _moderationPolicies;
    private readonly IModerationNotificationService? _moderationNotifications;
    private readonly ISystemAudit? _audit;
    private readonly ICandidateScoringSettingsRepository? _scoringSettingsRepository;

    public UpdateJobCriteriaHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork,
        UpdateJobCriteriaValidator validator,
        AnalyzeJobHandler analyzeJobHandler,
        IContentModerationPolicyRepository? moderationPolicies = null,
        IModerationNotificationService? moderationNotifications = null,
        ISystemAudit? audit = null,
        ICandidateScoringSettingsRepository? scoringSettingsRepository = null)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _analyzeJobHandler = analyzeJobHandler;
        _moderationPolicies = moderationPolicies;
        _moderationNotifications = moderationNotifications;
        _audit = audit;
        _scoringSettingsRepository = scoringSettingsRepository;
    }

    public async Task<Result<JobCriteriaManagementDto>> HandleAsync(
        UpdateJobCriteriaCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        _validator.Validate(command);

        var job = await _jobRepository.GetWithDetailsByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var isExpiredByTime = job.Status == JobStatus.Open
            && job.ExpiredAtUtc.HasValue
            && job.ExpiredAtUtc.Value <= DateTime.UtcNow;
        if (job.Status is JobStatus.Closed or JobStatus.Expired
            || isExpiredByTime
            || job.ManagerModerationStatus == JobManagerModerationStatus.Rejected
            || job.AiModerationStatus == JobAiModerationStatus.Rejected)
            throw new AppException(ErrorCode.JobStatusNotEditable);

        var previousModerationStatus = job.ManagerModerationStatus;
        var previousAiStatus = job.AiModerationStatus;

        var incomingCriteria = command.Criteria ?? Array.Empty<JobCriterionInputDto>();

        var incomingTuples = incomingCriteria
            .Select(c => (c.Id, c.CriterionName, c.CriterionValue, c.IsRequired))
            .ToList();

        bool criteriaChanged = JobCriteriaRules.HasCriteriaChanged(job.JobCandidateCriteria, incomingTuples);

        // Khi da co ung vien nop don, khoa cung khong cho phep thay doi bo tieu chi AI
        if (job.Applications.Count > 0)
        {
            if (criteriaChanged)
                throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);

            var settings = _scoringSettingsRepository is not null && job.JobCandidateCriteria.Count > 0
                ? await _scoringSettingsRepository.GetAsync(cancellationToken)
                : CandidateScoringSettings.Default;
            return Result<JobCriteriaManagementDto>.Success(
                GetJobCriteriaHandler.MapToDto(job, settings.GeneralCriterionPassThreshold));
        }

        if (!criteriaChanged)
        {
            return Result<JobCriteriaManagementDto>.Success(GetJobCriteriaHandler.MapToDto(job));
        }

        var proposedCriteria = incomingCriteria
            .Select(item => new JobCandidateCriterion
            {
                JobId = job.Id,
                CriterionName = item.CriterionName.Trim(),
                CriterionValue = item.CriterionValue.Trim(),
                IsRequired = item.IsRequired
            })
            .ToList();

        // Neu Job dang OPEN (va khong o trang thai Manager yeu cau chinh sua) va tieu chi thay doi,
        // chay lai AI Moderation tren ban nhap truoc khi mo transaction ghi DB
        // (khong giu row lock trong luc cho Gemini API tra ve, va khong mutate entity som neu co ung vien nop don xen ngang).
        // Neu tin dang o ChangesRequested, dong bo voi UpdateJobPostingHandler: bo qua AI va chuyen thang ve Pending cho Manager duyet.
        AiModerationResult? moderationDecision = null;
        AiModerationFailureInfo? geminiFailure = null;
        bool bypassAiForChangesRequested = job.Status == JobStatus.Open
            && previousModerationStatus == JobManagerModerationStatus.ChangesRequested;
        if (job.Status == JobStatus.Open && !bypassAiForChangesRequested)
        {
            var moderationDraft = new Job
            {
                Id = job.Id,
                RecruiterId = job.RecruiterId,
                CategoryId = job.CategoryId,
                Title = job.Title,
                Description = job.Description,
                Requirements = job.Requirements,
                Address = job.Address,
                Salary = job.Salary,
                SalaryType = job.SalaryType,
                JobType = job.JobType,
                Status = job.Status,
                CoverImageUrl = job.CoverImageUrl,
                JobCandidateCriteria = proposedCriteria
            };
            try
            {
                var moderationResult = await _analyzeJobHandler.HandleAsync(
                    JobAiModeration.CreateCommand(moderationDraft),
                    recruiterId,
                    cancellationToken);
                if (moderationResult.Value.Status == AiAnalysisStatus.Failed)
                {
                    geminiFailure = AiModerationFailureDiagnostics.FromFailedResult(moderationResult.Value);
                }
                else
                {
                    moderationDecision = moderationResult.Value;
                }
            }
            catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
            {
                geminiFailure = AiModerationFailureDiagnostics.Describe(ex);
            }
        }

        // Khoa dong job va kiem tra lai tinh toan ven BR-23 ngay truoc khi ghi de tieu chi trong transaction
        await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            if (await _jobRepository.HasApplicationsForJobForUpdateAsync(job.Id, cancellationToken))
                throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);

            job.JobCandidateCriteria.Clear();
            foreach (var criterion in proposedCriteria)
            {
                job.JobCandidateCriteria.Add(criterion);
            }

            if (bypassAiForChangesRequested)
            {
                job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
            }
            else if (job.Status == JobStatus.Open && geminiFailure is not null)
            {
                JobAiModeration.HoldModerationUnavailableForManager(
                    job,
                    AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure),
                    geminiFailure.ErrorCode);
            }
            else if (job.Status == JobStatus.Open && moderationDecision is not null)
            {
                bool wasAiHeld = previousAiStatus is JobAiModerationStatus.Pending or JobAiModerationStatus.Flagged;
                await JobAiModeration.ApplyResultAsync(
                    job,
                    moderationDecision,
                    _moderationPolicies,
                    cancellationToken,
                    clearPendingHoldOnClean: wasAiHeld && previousModerationStatus != JobManagerModerationStatus.ChangesRequested,
                    convertBlockedToFlagged: true,
                    hideOnFindings: true);

                // Chỉ giữ lại hàng đợi Pending nếu tin đang chờ duyệt thủ công (không phải do AI gắn cờ/tạm giữ)
                if (!wasAiHeld
                    && previousModerationStatus == JobManagerModerationStatus.Pending
                    && job.AiModerationStatus != JobAiModerationStatus.Rejected
                    && job.ManagerModerationStatus != JobManagerModerationStatus.Rejected)
                {
                    job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
                }
            }
            else if (job.Status == JobStatus.Draft)
            {
                job.AiModerationStatus = JobAiModerationStatus.Pending;
                job.AiConfidenceScore = null;
                job.AiModerationResultJson = null;
                job.ManagerModerationStatus = JobManagerModerationStatus.NotRequired;
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }

        if (_moderationNotifications is not null && job.Status == JobStatus.Open)
        {
            try
            {
                bool wasUnderModerationReview = previousModerationStatus is JobManagerModerationStatus.ChangesRequested
                    or JobManagerModerationStatus.Pending;
                if (wasUnderModerationReview)
                {
                    await _moderationNotifications.NotifyManagersJobUpdatedByRecruiterAsync(
                        job.Id, job.Title, job.AiModerationStatus, job.ManagerModerationStatus, previousModerationStatus, cancellationToken);
                }
                else if (previousModerationStatus != JobManagerModerationStatus.Pending
                    && job.ManagerModerationStatus == JobManagerModerationStatus.Pending)
                {
                    await _moderationNotifications.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                }
            }
            catch
            {
                // Best-effort notification; do not fail criteria update after DB commit.
            }
        }

        if (geminiFailure is not null)
        {
            await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                _audit,
                _moderationNotifications,
                "JOB",
                job.Id,
                job.Title,
                "UpdateJobCriteria",
                recruiterId,
                geminiFailure,
                cancellationToken);
        }

        var updatedJob = await _jobRepository.GetWithDetailsByIdAsync(job.Id, cancellationToken) ?? job;
        return Result<JobCriteriaManagementDto>.Success(GetJobCriteriaHandler.MapToDto(updatedJob));
    }
}
