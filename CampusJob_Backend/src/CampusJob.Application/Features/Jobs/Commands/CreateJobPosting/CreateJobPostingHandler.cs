using CampusJob.Domain.Rules;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingHandler(
    ICurrentUser currentUser,
    IJobRepository jobRepository,
    IRecruiterRepository recruiterRepository,
    ILocationService locationService,
    IUnitOfWork unitOfWork,
    CreateJobPostingValidator validator,
    AnalyzeJobHandler analyzeJobHandler,
    IModerationNotificationService? moderationNotificationService = null)
{
    public async Task<Result<CreateJobPostingResultDto>> HandleAsync(
        CreateJobPostingCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        validator.Validate(command);

        if (!await recruiterRepository.ExistsAsync(recruiterId, cancellationToken))
            throw new AppException(ErrorCode.RecruiterProfileNotFound);

        if (!await jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken))
            throw new AppException(ErrorCode.CategoryNotFound);

        if (command.RequiredSkills is { Count: > 0 })
        {
            var skillIds = command.RequiredSkills.Select(skill => skill.SkillId).ToList();
            if (!await jobRepository.AllSkillsExistAsync(skillIds, cancellationToken))
                throw new AppException(ErrorCode.SkillNotFound);
        }

        double latitude;
        double longitude;
        if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            latitude = command.Latitude.Value;
            longitude = command.Longitude.Value;
        }
        else
        {
            var geocoded = await locationService.GeocodeAddressAsync(command.Address.Trim(), cancellationToken);
            if (geocoded is null)
                throw new AppException(ErrorCode.GeocodingFailed);

            latitude = geocoded.Value.Latitude;
            longitude = geocoded.Value.Longitude;
        }

        var job = new Job
        {
            RecruiterId = recruiterId,
            CategoryId = command.CategoryId,
            Title = command.Title.Trim(),
            Description = command.Description.Trim(),
            Requirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim(),
            Urgent = command.Urgent,
            Address = command.Address.Trim(),
            Location = new Point(longitude, latitude) { SRID = 4326 },
            Salary = command.Salary,
            SalaryType = command.SalaryType,
            Status = command.PublishNow ? JobStatus.Open : JobStatus.Draft,
            ExpiredAtUtc = command.ExpiredAtUtc,
            JobTimeSlots = command.Shifts.Select(shift => new JobTimeSlot
            {
                WorkDate = shift.WorkDate,
                StartTime = shift.StartTime,
                EndTime = shift.EndTime,
                Vacancies = shift.Vacancies
            }).ToList(),
            JobRequiredSkills = command.RequiredSkills?.Select(skill => new JobRequiredSkill
            {
                SkillId = skill.SkillId,
                MinimumLevel = skill.MinimumLevel
            }).ToList() ?? [],
            JobCandidateCriteria = command.CandidateCriteria?.Select(criterion => new JobCandidateCriterion
            {
                CriterionName = criterion.CriterionName.Trim(),
                CriterionValue = criterion.CriterionValue.Trim(),
                IsRequired = criterion.IsRequired
            }).ToList() ?? []
        };

        // External AI calls must complete before opening the database transaction.
        if (command.PublishNow)
        {
            var result = await analyzeJobHandler.HandleAsync(
                JobAiModeration.CreateCommand(job), recruiterId, cancellationToken);
            JobAiModeration.ApplyResult(job, result.Value);
        }

        job.CreatedAtUtc = DateTime.UtcNow;
        if (JobPublicationRules.IsPublic(job, job.CreatedAtUtc))
        {
            job.FeaturedScore = FeaturedJobScoring.Compute(
                new FeaturedJobScoringInput(
                    job.Urgent,
                    job.CreatedAtUtc,
                    ValidApplicationCount: 0,
                    SaveCount: 0,
                    ViewCount: 0,
                    HasAvailableShift: job.JobTimeSlots.Count > 0,
                    RecruiterIsVerified: true,
                    ConfirmedReportCount: 0,
                    PendingReportCount: 0),
                job.CreatedAtUtc,
                new FeaturedJobScoringWeights());
            job.FeaturedScoreUpdatedAtUtc = job.CreatedAtUtc;
        }
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (command.PublishNow)
            {
                var quota = await recruiterRepository.GetQuotaByRecruiterIdAsync(recruiterId, cancellationToken);
                if (command.Urgent)
                {
                    if (quota is null || quota.UrgentPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientUrgentQuota);
                    quota.UrgentPostsRemaining--;
                }
                else
                {
                    if (quota is null || quota.NormalPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientNormalQuota);
                    quota.NormalPostsRemaining--;
                }

                await recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
            }

            await jobRepository.AddAsync(job, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (command.PublishNow)
            {
                await recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                {
                    RecruiterId = recruiterId,
                    JobId = job.Id,
                    QuotaType = command.Urgent
                        ? RecruiterQuotaLedgerQuotaType.Urgent
                        : RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = -1,
                    Reason = RecruiterQuotaLedgerReason.JobPosted,
                    CreatedAtUtc = job.CreatedAtUtc
                }, cancellationToken);
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);

            if (job.ManagerModerationStatus == JobManagerModerationStatus.Pending && moderationNotificationService is not null)
            {
                await moderationNotificationService.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                await moderationNotificationService.NotifyRecruiterJobPendingReviewAsync(recruiterId, job.Id, job.Title, cancellationToken);
            }

            return Result<CreateJobPostingResultDto>.Success(new(
                JobId: job.Id,
                Status: job.Status.ToString().ToUpperInvariant(),
                AiModerationStatus: job.AiModerationStatus.ToString().ToUpperInvariant(),
                ManagerModerationStatus: job.ManagerModerationStatus == JobManagerModerationStatus.Pending
                    ? "PENDING"
                    : "NOT_REQUIRED",
                QuotaConsumed: command.PublishNow));
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}