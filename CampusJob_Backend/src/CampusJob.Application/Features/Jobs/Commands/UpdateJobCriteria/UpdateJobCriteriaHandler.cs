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
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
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

    public UpdateJobCriteriaHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork,
        UpdateJobCriteriaValidator validator,
        AnalyzeJobHandler analyzeJobHandler,
        IContentModerationPolicyRepository? moderationPolicies = null,
        IModerationNotificationService? moderationNotifications = null)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _analyzeJobHandler = analyzeJobHandler;
        _moderationPolicies = moderationPolicies;
        _moderationNotifications = moderationNotifications;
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

        if (job.Status is JobStatus.Closed or JobStatus.Expired
            || job.ManagerModerationStatus == JobManagerModerationStatus.Rejected
            || job.AiModerationStatus == JobAiModerationStatus.Rejected)
            throw new AppException(ErrorCode.JobStatusNotEditable);

        var previousModerationStatus = job.ManagerModerationStatus;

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

            return Result<JobCriteriaManagementDto>.Success(GetJobCriteriaHandler.MapToDto(job));
        }

        if (!criteriaChanged)
        {
            return Result<JobCriteriaManagementDto>.Success(GetJobCriteriaHandler.MapToDto(job));
        }

        // Cap nhat danh sach tieu chi moi
        job.JobCandidateCriteria.Clear();
        foreach (var item in incomingCriteria)
        {
            job.JobCandidateCriteria.Add(new JobCandidateCriterion
            {
                JobId = job.Id,
                CriterionName = item.CriterionName.Trim(),
                CriterionValue = item.CriterionValue.Trim(),
                IsRequired = item.IsRequired
            });
        }

        // Neu Job dang OPEN va tieu chi thay doi, chay lai AI Moderation truoc khi luu DB
        if (job.Status == JobStatus.Open)
        {
            var moderationResult = await _analyzeJobHandler.HandleAsync(
                JobAiModeration.CreateCommand(job),
                recruiterId,
                cancellationToken);
            await JobAiModeration.ApplyResultAsync(job, moderationResult.Value, _moderationPolicies, cancellationToken);

            // Khong cho phep sua tieu chi de bo qua trang thai cho Manager duyet / yeu cau chinh sua
            if (previousModerationStatus is JobManagerModerationStatus.Pending or JobManagerModerationStatus.ChangesRequested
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
                    if (job.ManagerModerationStatus == JobManagerModerationStatus.Pending)
                    {
                        await _moderationNotifications.NotifyRecruiterJobPendingReviewAsync(recruiterId, job.Id, job.Title, cancellationToken);
                    }
                }
                else if (previousModerationStatus != JobManagerModerationStatus.Pending
                    && job.ManagerModerationStatus == JobManagerModerationStatus.Pending)
                {
                    await _moderationNotifications.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                    await _moderationNotifications.NotifyRecruiterJobPendingReviewAsync(recruiterId, job.Id, job.Title, cancellationToken);
                }
            }
            catch
            {
                // Best-effort notification; do not fail criteria update after DB commit.
            }
        }

        var updatedJob = await _jobRepository.GetWithDetailsByIdAsync(job.Id, cancellationToken) ?? job;
        return Result<JobCriteriaManagementDto>.Success(GetJobCriteriaHandler.MapToDto(updatedJob));
    }
}
