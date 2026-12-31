using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Reviews;
using CampusJob.Application.Features.CandidateEvaluations;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail
{
    public class GetRecruiterCandidateDetailHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly ICandidateScoringSettingsRepository _scoringSettingsRepository;

        public GetRecruiterCandidateDetailHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository,
            IApplicationRepository applicationRepository,
            ICandidateScoringSettingsRepository scoringSettingsRepository)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _applicationRepository = applicationRepository;
            _scoringSettingsRepository = scoringSettingsRepository;
        }

        public async Task<Result<RecruiterCandidateDetailDto>> HandleAsync(GetRecruiterCandidateDetailQuery query, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            JobPostingValidationRules.EnsurePositiveJobAndApplicationId(query.JobId, query.ApplicationId);

            var job = await _jobRepository.GetByIdAsync(query.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);

            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            var app = await _applicationRepository.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, cancellationToken);
            if (app is null)
                throw new AppException(ErrorCode.ApplicationNotFound);

            var nowUtc = DateTime.UtcNow;
            var workWindow = app.JobRecurringShift is { } recurringShift
                ? VietnamTimeHelper.GetRecurringShiftWindowUtc(recurringShift)
                : app.JobTimeSlot is { } timeSlot
                    ? VietnamTimeHelper.GetShiftIntervalUtc(timeSlot.WorkDate, timeSlot.StartTime, timeSlot.EndTime)
                    : null;
            var (confirmedCount, activeOfferedCount, _) = app.JobRecurringShift != null
                ? app.JobRecurringShift.GetCapacityStats(nowUtc)
                : app.JobTimeSlot != null
                    ? app.JobTimeSlot.GetCapacityStats(nowUtc)
                    : ((app.Job ?? job).JobType == JobType.ProjectDeadline
                        ? (
                            (app.Job ?? job).Applications?.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed) ?? 0,
                            (app.Job ?? job).Applications?.Count(a => a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc)) ?? 0,
                            0
                        )
                        : (0, 0, 0));

            var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync([app.JobSeekerId], cancellationToken);
            reputationMap.TryGetValue(app.JobSeekerId, out var rep);
            var criteriaById = app.ApplicationCriteriaResults
                .GroupBy(r => r.CriterionId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.EvaluatedAtUtc).First());
            var jobCriteria = app.Job?.JobCandidateCriteria.OrderBy(c => c.Id).ToList() ?? new();
            var scoringSettings = jobCriteria.Count == 0
                ? CandidateScoringSettings.Default
                : await _scoringSettingsRepository.GetAsync(cancellationToken);
            var generalCriterionIds = app.Job is null
                ? Array.Empty<long>()
                : CandidateScoringRules.GetGeneralCriterionIds(app.Job.Title is null
                    ? new Job { Title = job.Title, JobCandidateCriteria = app.Job.JobCandidateCriteria }
                    : app.Job);
            var plans = jobCriteria.ToDictionary(c => c.Id, PersonalCriterionClassifier.Classify);
            var totalCriteriaWeight = CandidateMatchPercentage.Scored(jobCriteria)
                .Sum(c => scoringSettings.GetWeight(c.IsRequired));
            var matchPercentage = CandidateMatchPercentage.Calculate(
                app.AiScreeningTask?.Status, jobCriteria, criteriaById, scoringSettings, generalCriterionIds);

            var evaluations = jobCriteria.Select(c =>
            {
                criteriaById.TryGetValue(c.Id, out var eval);
                var evaluator = plans[c.Id].Evaluator;
                return new CandidateCriterionEvaluationDto(
                    c.Id,
                    c.CriterionName,
                    c.CriterionValue,
                    c.IsRequired,
                    eval is null ? null
                        : evaluator == CriterionEvaluator.Recruiter ? CriteriaMatchStatus.Unknown
                        : CandidateScoringRules.GetCriterionMatchStatus(
                            eval, generalCriterionIds.Contains(c.Id), scoringSettings.GeneralCriterionPassThreshold),
                    eval is not null && evaluator == CriterionEvaluator.Recruiter
                        ? PersonalCriterionEvaluator.RecruiterReason
                        : eval?.AiReason,
                    eval?.EvaluatedAtUtc,
                    eval is null ? null
                        : evaluator == CriterionEvaluator.Recruiter ? 0m
                        : CandidateMatchPercentage.GetCriterionPercentage(eval),
                    evaluator == CriterionEvaluator.Recruiter
                        ? 0m
                        : Math.Round(100m * scoringSettings.GetWeight(c.IsRequired) / totalCriteriaWeight, 2,
                            MidpointRounding.AwayFromZero),
                    evaluator.ToString().ToUpperInvariant());
            }).ToList();

            var aiScreeningStatus = AiScreeningStatusNames.For(app, jobCriteria.Count > 0);
            var skills = app.JobSeeker?.JobSeekerSkills
                .Where(s => s.Skill != null)
                .OrderBy(s => s.Skill.Name)
                .Select(s => new CandidateSkillItemDto(s.SkillId, s.Skill.Name, s.ProficiencyLevel))
                .ToList() ?? new List<CandidateSkillItemDto>();

            var portfolio = app.JobSeeker?.JobSeekerPortfolioMedia
                .OrderBy(m => m.DisplayOrder)
                .ThenBy(m => m.Id)
                .Select(m => new CandidatePortfolioItemDto(m.Id, m.MediaType, m.MediaUrl, m.Caption, m.DisplayOrder))
                .ToList() ?? new List<CandidatePortfolioItemDto>();

            var history = app.ApplicationStatusHistories
                .OrderByDescending(h => h.CreatedAtUtc)
                .ThenByDescending(h => h.Id)
                .Select(h => new ApplicationStatusHistoryItemDto(h.Id, h.OldStatus, h.NewStatus, h.ReasonCode, h.Details, h.ActorUserId, h.CreatedAtUtc))
                .ToList();

            var reviewDto = app.Review != null
                ? new CandidateApplicationReviewDto(app.Review.Id, app.Review.Rating, app.Review.Comment, app.Review.CreatedAtUtc, app.Review.IsHidden)
                : null;

            var targetJob = app.Job ?? job;
            var detailDto = new RecruiterCandidateDetailDto
            {
                ApplicationId = app.Id,
                JobId = app.JobId,
                JobTitle = app.Job?.Title ?? job.Title,
                JobStatus = targetJob.Status,
                CanSendOffer = JobPublicationRules.CanSendOffer(targetJob, nowUtc),
                JobTimeSlotId = app.JobTimeSlotId,
                JobRecurringShiftId = app.JobRecurringShiftId,
                RecurringShiftName = app.JobRecurringShift?.ShiftName,
                RecurringDaysOfWeek = app.JobRecurringShift?.DaysOfWeek,
                RecurringStartDate = app.JobRecurringShift?.StartDate,
                RecurringEndDate = app.JobRecurringShift?.EndDate,
                WorkStartsAtUtc = workWindow?.StartUtc,
                WorkEndsAtUtc = workWindow?.EndUtc,
                FirstShiftEndsAtUtc = app.JobRecurringShift is { } firstRec
                    ? VietnamTimeHelper.GetRecurringFirstShiftEndUtc(firstRec)
                    : app.JobTimeSlot is not null
                        ? workWindow?.EndUtc
                        : null,
                JobType = (app.Job ?? job).JobType,
                Deadline = (app.Job ?? job).Deadline,
                IsRemote = (app.Job ?? job).IsRemote,
                WorkDate = app.JobRecurringShift?.StartDate
                    ?? app.JobTimeSlot?.WorkDate
                    ?? ((app.Job ?? job).JobType == JobType.ProjectDeadline && (app.Job ?? job).Deadline.HasValue
                        ? DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime((app.Job ?? job).Deadline!.Value))
                        : DateOnly.MinValue),
                StartTime = app.JobRecurringShift?.StartTime ?? app.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
                EndTime = app.JobRecurringShift?.EndTime ?? app.JobTimeSlot?.EndTime ?? TimeSpan.Zero,
                ShiftVacancies = app.JobRecurringShift?.Vacancies
                    ?? app.JobTimeSlot?.Vacancies
                    ?? ((app.Job ?? job).JobType == JobType.ProjectDeadline ? (app.Job ?? job).Vacancies : 0),
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = activeOfferedCount,
                Status = app.Status,
                StatusReason = app.StatusReason,
                CoverLetter = app.CoverLetter,
                CvSnapshotUrl = app.CvSnapshotUrl,
                AppliedAtUtc = app.AppliedAtUtc,
                OfferedAtUtc = ApplicationWorkMapping.AsUtc(app.OfferedAtUtc),
                OfferExpiresAtUtc = ApplicationWorkMapping.AsUtc(app.OfferExpiresAtUtc),
                RespondedAtUtc = ApplicationWorkMapping.AsUtc(app.RespondedAtUtc),
                ConfirmedAtUtc = ApplicationWorkMapping.AsUtc(app.ConfirmedAtUtc),
                CompletedAtUtc = app.CompletedAtUtc,
                JobSeekerId = app.JobSeekerId,
                FullName = app.JobSeeker?.User?.FullName ?? app.JobSeeker?.User?.Username ?? string.Empty,
                Email = ApplicationContactPolicy.CanView(app.Status) ? app.JobSeeker?.User?.Email : null,
                PhoneNumber = ApplicationContactPolicy.CanView(app.Status) ? app.JobSeeker?.User?.PhoneNumber : null,
                Gender = app.JobSeeker?.User?.Gender,
                DateOfBirth = app.JobSeeker?.User?.DateOfBirth,
                AvatarUrl = app.JobSeeker?.User?.AvatarUrl,
                Address = app.JobSeeker?.Address,
                SelfIntroduction = app.JobSeeker?.SelfIntroduction,
                AverageRating = rep.AverageRating,
                TotalReviewsCount = rep.TotalReviews,
                CompletedShiftsCount = rep.CompletedCount,
                NoShowCount = rep.NoShowCount,
                Skills = skills,
                PortfolioMedia = portfolio,
                WorkExperiences = app.JobSeeker?.WorkExperiences.OrderByDescending(e => e.IsCurrent)
                    .ThenByDescending(e => e.StartDate).ThenByDescending(e => e.Id)
                    .Select(CampusJob.Application.Features.JobSeekers.DTOs.ProfileWorkExperienceDto.From).ToList()
                    ?? new List<CampusJob.Application.Features.JobSeekers.DTOs.ProfileWorkExperienceDto>(),
                AiScreeningStatus = aiScreeningStatus,
                AiMatchPercentage = matchPercentage,
                HasAiConsent = app.AiConsentAtUtc is not null,
                AiManualReviewReason = app.AiScreeningTask?.Status == AiScreeningTaskStatus.ManualReview
                    ? app.AiScreeningTask.LastError
                    : null,
                AiScreeningRecommendation = CandidateMatchPercentage.GetRecommendation(
                    app.AiScreeningTask?.Status, matchPercentage, jobCriteria, criteriaById, scoringSettings,
                    generalCriterionIds),
                CriteriaEvaluations = evaluations,
                StatusHistory = history,
                Review = reviewDto,
                IsReviewEligible = CandidateReviewPolicy.IsReviewEligible((app.Job ?? job).JobType, (app.Job ?? job).IsRemote),
                ReviewDeadlineUtc = CandidateReviewPolicy.IsReviewEligible((app.Job ?? job).JobType, (app.Job ?? job).IsRemote)
                    ? CandidateReviewPolicy.GetSubmissionDeadlineUtc(app.CompletedAtUtc)
                    : null,
                CanSubmitReview = CandidateReviewPolicy.CanSubmitReview(
                    (app.Job ?? job).JobType,
                    (app.Job ?? job).IsRemote,
                    app.Status,
                    app.Review is not null,
                    app.CompletedAtUtc,
                    nowUtc)
            };

            return Result<RecruiterCandidateDetailDto>.Success(detailDto);
        }
    }    
}
