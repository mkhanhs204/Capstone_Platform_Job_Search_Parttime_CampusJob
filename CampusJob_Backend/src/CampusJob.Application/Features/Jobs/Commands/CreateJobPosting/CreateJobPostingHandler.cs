using CampusJob.Domain.Rules;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Moderation;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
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
    IModerationNotificationService? moderationNotificationService = null,
    IContentModerationPolicyRepository? moderationPolicies = null,
    IAdminAreaResolver? adminAreaResolver = null,
    ISystemAudit? audit = null)
{
    public async Task<Result<CreateJobPostingResultDto>> HandleAsync(
        CreateJobPostingCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        validator.Validate(command);

        var recruiter = await recruiterRepository.GetByIdAsync(recruiterId, cancellationToken);
        if (recruiter is null)
            throw new AppException(ErrorCode.RecruiterProfileNotFound);
        if (command.PublishNow)
        {
            if (!recruiter.HasContactMethod())
                throw new AppException(ErrorCode.RecruiterContactMethodRequired);
            if (!recruiter.HasCompletePublishingProfile())
                throw new AppException(ErrorCode.RecruiterProfileIncomplete);
        }

        if (!await jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken))
            throw new AppException(ErrorCode.CategoryNotFound);

        if (!command.PublishNow)
        {
            var draftCount = await jobRepository.CountDraftJobsByRecruiterAsync(recruiterId, cancellationToken);
            if (draftCount >= JobPostingValidationRules.MaxDraftJobsPerRecruiter)
                throw new AppException(ErrorCode.DraftJobLimitReached);
        }

        string finalAddress = command.IsRemote && string.IsNullOrWhiteSpace(command.Address)
            ? "Làm việc trực tuyến (Online)"
            : command.Address.Trim();

        double latitude;
        double longitude;
        JobLocationSource locationSource;
        DateTime? locationConfirmedAtUtc = null;
        string? oldFormattedAddress = null;

        if (command.IsRemote)
        {
            if (command.Latitude.HasValue && command.Longitude.HasValue)
            {
                latitude = command.Latitude.Value;
                longitude = command.Longitude.Value;
            }
            else if (recruiter.Location != null)
            {
                latitude = recruiter.Location.Y;
                longitude = recruiter.Location.X;
            }
            else
            {
                latitude = 21.0134;
                longitude = 105.5253;
            }

            locationSource = JobLocationSource.FallbackCoordinate;
        }
        else if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            latitude = command.Latitude.Value;
            longitude = command.Longitude.Value;

            if (command.IsGeocodeFallback ||
                command.LocationOrigin == JobLocationOrigin.FallbackCoordinate ||
                JobDiscoveryLocationRules.IsKnownFallbackForAddress(latitude, longitude, finalAddress))
            {
                locationSource = JobLocationSource.FallbackCoordinate;
            }
            else if (command.LocationOrigin == JobLocationOrigin.RecruiterConfirmedPin)
            {
                locationSource = JobLocationSource.RecruiterConfirmedPin;
                locationConfirmedAtUtc = DateTime.UtcNow;
            }
            else
            {
                locationSource = JobLocationSource.GeocodedAddress;
            }
        }
        else
        {
            var detailed = await locationService.GeocodeAddressDetailedAsync(finalAddress, cancellationToken);
            if (detailed is not null)
            {
                latitude = detailed.Latitude;
                longitude = detailed.Longitude;
                oldFormattedAddress = detailed.OldFormattedAddress;
                locationSource = detailed.IsFallback || JobDiscoveryLocationRules.IsKnownFallbackForAddress(latitude, longitude, finalAddress)
                    ? JobLocationSource.FallbackCoordinate
                    : JobLocationSource.GeocodedAddress;
            }
            else
            {
                var geocoded = await locationService.GeocodeAddressAsync(finalAddress, cancellationToken);
                if (geocoded is null)
                    throw new AppException(ErrorCode.GeocodingFailed);

                latitude = geocoded.Value.Latitude;
                longitude = geocoded.Value.Longitude;
                locationSource = JobDiscoveryLocationRules.IsKnownFallbackForAddress(latitude, longitude, finalAddress)
                    ? JobLocationSource.FallbackCoordinate
                    : JobLocationSource.GeocodedAddress;
            }
        }

        ResolvedJobAdminArea? resolvedArea = null;
        if (!command.IsRemote && locationSource != JobLocationSource.FallbackCoordinate && adminAreaResolver is not null)
        {
            resolvedArea = await adminAreaResolver.ResolveJobAreaAsync(
                latitude,
                longitude,
                finalAddress,
                oldFormattedAddress,
                cancellationToken);
        }

        var job = new Job
        {
            RecruiterId = recruiterId,
            CategoryId = command.CategoryId,
            Title = command.Title.Trim(),
            Description = command.Description.Trim(),
            Requirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim(),
            Urgent = command.Urgent,
            Address = finalAddress,
            Location = new Point(longitude, latitude) { SRID = 4326 },
            ProvinceCode = resolvedArea?.ProvinceCode,
            WardCode = resolvedArea?.WardCode,
            LegacyDistrictCode = resolvedArea?.LegacyDistrictCode,
            AreaResolvedBy = resolvedArea?.ResolvedBy ?? JobAreaResolutionSource.Unresolved,
            LocationSource = locationSource,
            LocationConfirmedAtUtc = locationConfirmedAtUtc,
            Salary = command.Salary,
            SalaryType = command.SalaryType,
            Status = command.PublishNow ? JobStatus.Open : JobStatus.Draft,
            ExpiredAtUtc = command.ExpiredAtUtc,
            JobType = command.JobType,
            Vacancies = command.JobType == JobType.ProjectDeadline ? command.Vacancies : (command.Vacancies > 0 ? command.Vacancies : 1),
            Deadline = command.JobType == JobType.ProjectDeadline ? command.Deadline : null,
            IsRemote = command.IsRemote,
            JobTimeSlots = command.JobType == JobType.SpecificShift && command.Shifts != null
                ? command.Shifts.Select(shift => new JobTimeSlot
                {
                    WorkDate = shift.WorkDate,
                    StartTime = shift.StartTime,
                    EndTime = shift.EndTime,
                    Vacancies = shift.Vacancies
                }).ToList()
                : new List<JobTimeSlot>(),
            RecurringShifts = command.JobType == JobType.RecurringParttime && command.RecurringShifts != null
                ? command.RecurringShifts.Select(rs => new JobRecurringShift
                {
                    ShiftName = !string.IsNullOrWhiteSpace(rs.ShiftName)
                        ? rs.ShiftName.Trim()
                        : JobPostingValidationRules.GenerateDefaultShiftName(rs.StartTime, rs.EndTime),
                    DaysOfWeek = JobPostingValidationRules.NormalizeRecurringDays(rs.DaysOfWeek),
                    StartTime = rs.StartTime,
                    EndTime = rs.EndTime,
                    StartDate = rs.StartDate,
                    EndDate = rs.EndDate,
                    Vacancies = rs.Vacancies
                }).ToList()
                : new List<JobRecurringShift>(),
            JobCandidateCriteria = command.CandidateCriteria?.Select(criterion => new JobCandidateCriterion
            {
                CriterionName = criterion.CriterionName.Trim(),
                CriterionValue = criterion.CriterionValue.Trim(),
                IsRequired = criterion.IsRequired
            }).ToList() ?? []
        };

        // Pre-check quota before invoking external AI moderation to avoid wasting AI calls when out of quota.
        // Quota is still re-checked and decremented inside the transaction below to guard against races.
        bool heldForPendingCoverImage = command.PublishNow && command.HasPendingCoverImage;
        AiModerationFailureInfo? geminiFailure = null;
        if (command.PublishNow)
        {
            var preCheckQuota = await recruiterRepository.GetQuotaByRecruiterIdAsync(recruiterId, cancellationToken);
            if (command.Urgent)
            {
                if (preCheckQuota is null || preCheckQuota.UrgentPostsRemaining < 1)
                    throw new AppException(ErrorCode.InsufficientUrgentQuota);
            }
            else
            {
                if (preCheckQuota is null || preCheckQuota.NormalPostsRemaining < 1)
                    throw new AppException(ErrorCode.InsufficientNormalQuota);
            }

            if (heldForPendingCoverImage)
            {
                // Giữ tin lại (chưa công khai) chờ bước tải ảnh bìa để AI kiểm duyệt đồng thời cả văn bản lẫn ảnh.
                JobAiModeration.HoldPendingCoverModeration(job);
            }
            else
            {
                try
                {
                    var result = await analyzeJobHandler.HandleAsync(
                        JobAiModeration.CreateCommand(job), recruiterId, cancellationToken);
                    if (result.Value.Status == AiAnalysisStatus.Failed)
                    {
                        geminiFailure = AiModerationFailureDiagnostics.FromFailedResult(result.Value);
                        JobAiModeration.HoldModerationUnavailableForManager(
                            job,
                            AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure),
                            geminiFailure.ErrorCode);
                    }
                    else
                    {
                        await JobAiModeration.ApplyResultAsync(
                            job, result.Value, moderationPolicies, cancellationToken,
                            convertBlockedToFlagged: true);
                    }
                }
                catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
                {
                    // Khi Gemini gặp sự cố: không chặn NTD đăng tin; chuyển tin vào hàng chờ kiểm duyệt của Quản lý
                    // và ghi System Log + thông báo lỗi chi tiết cho Admin sau khi lưu DB.
                    geminiFailure = AiModerationFailureDiagnostics.Describe(ex);
                    JobAiModeration.HoldModerationUnavailableForManager(
                        job,
                        AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure),
                        geminiFailure.ErrorCode);
                }
            }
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
                    HasAvailableShift: job.JobType switch
                    {
                        JobType.RecurringParttime => job.RecurringShifts.Count > 0,
                        JobType.ProjectDeadline => true,
                        _ => job.JobTimeSlots.Count > 0
                    },
                    RecruiterIsVerified: recruiter.IsVerified,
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

            if (!heldForPendingCoverImage
                && job.ManagerModerationStatus == JobManagerModerationStatus.Pending
                && moderationNotificationService is not null)
            {
                await moderationNotificationService.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
            }

            if (geminiFailure is not null)
            {
                await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                    audit,
                    moderationNotificationService,
                    "JOB",
                    job.Id,
                    job.Title,
                    "CreateJobPosting",
                    recruiterId,
                    geminiFailure,
                    cancellationToken);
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
