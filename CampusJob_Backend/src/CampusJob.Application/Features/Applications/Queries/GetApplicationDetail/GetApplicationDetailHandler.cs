using CampusJob.Application.Features.Applications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;

public class GetApplicationDetailHandler
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ICandidateScoringSettingsRepository _scoringSettingsRepository;

    public GetApplicationDetailHandler(
        IApplicationRepository applicationRepository,
        ICurrentUser currentUser,
        ICandidateScoringSettingsRepository scoringSettingsRepository)
    {
        _applicationRepository = applicationRepository;
        _currentUser = currentUser;
        _scoringSettingsRepository = scoringSettingsRepository;
    }

    public async Task<Result<ApplicationDetailDto>> HandleAsync(GetApplicationDetailQuery query, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var application = await _applicationRepository.GetMyApplicationDetailAsync(query.ApplicationId, userId, cancellationToken);
        if (application == null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        var job = application.Job ?? application.JobTimeSlot?.Job;
        var recruiter = job?.Recruiter;
        // Project only applicant-visible fields; audit details and worker diagnostics remain internal.
        var history = application.ApplicationStatusHistories
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .Select(item => new ApplicationStatusHistoryDto(item.Id, item.OldStatus, item.NewStatus, item.ReasonCode, item.CreatedAtUtc))
            .ToArray();
        var generalCriterionIds = job is not null && application.ApplicationCriteriaResults.Any(item => item.MatchPercentage.HasValue)
            ? CandidateScoringRules.GetGeneralCriterionIds(job).ToHashSet()
            : [];
        var generalThreshold = generalCriterionIds.Count > 0
            ? (await _scoringSettingsRepository.GetAsync(cancellationToken)).GeneralCriterionPassThreshold
            : CandidateScoringSettings.DefaultGeneralCriterionPassThreshold;
        var criteria = application.ApplicationCriteriaResults
            .OrderBy(item => item.CriterionId)
            .Select(item => new ApplicationCriterionResultDto(item.CriterionId, item.Criterion?.CriterionName ?? string.Empty,
                item.Criterion is not null &&
                PersonalCriterionClassifier.Classify(item.Criterion).Evaluator == CriterionEvaluator.Recruiter
                    ? CriteriaMatchStatus.Unknown
                    : CandidateScoringRules.GetCriterionMatchStatus(
                        item, generalCriterionIds.Contains(item.CriterionId), generalThreshold), item.EvaluatedAtUtc))
            .ToArray();

        var dto = new ApplicationDetailDto(
            application.Id,
            application.JobId,
            application.JobTimeSlotId,
            job?.Title ?? string.Empty,
            job?.Description ?? string.Empty,
            job?.Address ?? string.Empty,
            recruiter?.CompanyName ?? string.Empty,
            recruiter?.LogoUrl,
            recruiter?.WebsiteUrl,
            application.JobTimeSlot?.WorkDate ?? application.JobRecurringShift?.StartDate ?? DateOnly.MinValue,
            application.JobTimeSlot?.StartTime ?? application.JobRecurringShift?.StartTime ?? TimeSpan.Zero,
            application.JobTimeSlot?.EndTime ?? application.JobRecurringShift?.EndTime ?? TimeSpan.Zero,
            job?.Salary,
            application.CoverLetter,
            application.Status,
            application.AppliedAtUtc,
            application.UpdatedAtUtc,
            ApplicationWorkMapping.AsUtc(application.OfferedAtUtc),
            ApplicationWorkMapping.AsUtc(application.OfferExpiresAtUtc),
            ApplicationWorkMapping.AsUtc(application.RespondedAtUtc),
            ApplicationWorkMapping.AsUtc(application.ConfirmedAtUtc),
            application.CompletedAtUtc,
            !string.IsNullOrWhiteSpace(application.CvSnapshotUrl),
            // A task queued before consent existed is never processed; do not show it as waiting.
            application.AiConsentAtUtc is null &&
                application.AiScreeningTask?.Status is AiScreeningTaskStatus.Pending or AiScreeningTaskStatus.Processing
                    ? null
                    : application.AiScreeningTask?.Status,
            history,
            criteria,
            ApplicationContactPolicy.GetRecruiterContact(application.Status, recruiter)
        ).WithWorkDetails(application);

        return Result<ApplicationDetailDto>.Success(dto);
    }
}
