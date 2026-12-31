using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.CandidateEvaluations;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobCandidates
{
    public class GetJobCandidatesHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly ICandidateScoringSettingsRepository _scoringSettingsRepository;

        public GetJobCandidatesHandler(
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

        public async Task<Result<PaginatedResult<RecruiterCandidateSummaryDto>>> HandleAsync(GetJobCandidatesQuery query, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            JobPostingValidationRules.EnsurePositiveJobId(query.JobId);

            var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
            var pageSize = query.PageSize switch
            {
                < 1 => 10,
                > 50 => 50,
                _ => query.PageSize,
            };

            var job = await _jobRepository.GetWithDetailsByIdAsync(query.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);

            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            // Kiem tra ca loc co thuoc ve Job ko
            if (query.JobTimeSlotId.HasValue && !job.JobTimeSlots.Any(s => s.Id == query.JobTimeSlotId.Value))
                throw new AppException(ErrorCode.JobShiftNotFound);
            if (query.JobRecurringShiftId.HasValue && !job.RecurringShifts.Any(r => r.Id == query.JobRecurringShiftId.Value))
                throw new AppException(ErrorCode.JobShiftNotFound);

            // Kiem tra va chuan hoa bo loc tieu chi AI 
            var normalizedMatchMode = string.IsNullOrWhiteSpace(query.MatchMode)
                ? "AND"
                : query.MatchMode.Trim().ToUpperInvariant();

            if (normalizedMatchMode is not ("AND" or "OR"))
                throw new AppException(ErrorCode.InvalidAiMatchFilterMode);

            var sort = query.SortBy?.Trim().ToUpperInvariant() switch
            {
                "NEWEST" => RecruiterCandidateSort.Newest,
                "OLDEST" => RecruiterCandidateSort.Oldest,
                "RATING" => RecruiterCandidateSort.Rating,
                "COMPLETED" => RecruiterCandidateSort.Completed,
                _ => RecruiterCandidateSort.AiScore
            };

            bool matchAllCriteria = normalizedMatchMode == "AND";
            var selectedCriterionIds = new HashSet<long>();
            var requiredCriterionIds = new HashSet<long>();

            if (query.MatchedCriterionIds is { Count: > 0 })
            {
                var jobCriterionIds = job.JobCandidateCriteria.Select(c => c.Id).ToHashSet();
                foreach (var criterionId in query.MatchedCriterionIds)
                {
                    if (!jobCriterionIds.Contains(criterionId))
                        throw new AppException(ErrorCode.JobCriterionNotFound);

                    selectedCriterionIds.Add(criterionId);
                }

                // A client may still send one of these; filtering on it would hide everyone.
                selectedCriterionIds.ExceptWith(job.JobCandidateCriteria
                    .Except(CandidateMatchPercentage.Scored(job.JobCandidateCriteria))
                    .Select(c => c.Id));
            }

            if (query.OnlyRequiredCriteriaMatched == true)
            {
                // A criterion left to the recruiter never matches, so requiring it would hide everyone.
                foreach (var reqCriterion in CandidateMatchPercentage.Scored(job.JobCandidateCriteria).Where(c => c.IsRequired))
                {
                    requiredCriterionIds.Add(reqCriterion.Id);
                }
            }

            var scoringSettings = job.JobCandidateCriteria.Count == 0
                ? CandidateScoringSettings.Default
                : await _scoringSettingsRepository.GetAsync(cancellationToken);
            var generalCriterionIds = CandidateScoringRules.GetGeneralCriterionIds(job);
            var evaluators = job.JobCandidateCriteria.ToDictionary(
                criterion => criterion.Id, criterion => PersonalCriterionClassifier.Classify(criterion).Evaluator);
            var unscoredCriterionIds = evaluators
                .Where(item => item.Value == CriterionEvaluator.Recruiter)
                .Select(item => item.Key)
                .ToArray();

            (IReadOnlyList<Domain.Entities.Application> applications, int totalCount) pagedResult;
            if (requiredCriterionIds.Count > 0 && selectedCriterionIds.Count > 0 && !matchAllCriteria)
            {
                // Tach rieng: loai bo cac tieu chi bat buoc (*) khoi tap OR de tranh luat hap thu Boolean A AND (A OR B) == A.
                // Bat buoc phai dat TAT CA tieu chi (*), VA neu co chon tieu chi tuy chon thi dat it nhat 1 (OR) trong cac tieu chi tuy chon do.
                var optionalSelectedIds = selectedCriterionIds
                    .Where(id => !requiredCriterionIds.Contains(id))
                    .ToList();

                if (optionalSelectedIds.Count > 0)
                {
                    pagedResult = await _applicationRepository.GetJobCandidatesPagedAsync(
                        query.JobId,
                        query.JobTimeSlotId,
                        query.Status,
                        query.Keyword,
                        optionalSelectedIds,
                        false,
                        query.AiScreeningStatus,
                        pageNumber,
                        pageSize,
                        cancellationToken,
                        query.JobRecurringShiftId,
                        requiredCriterionIds.ToList(),
                        sort,
                        scoringSettings,
                        generalCriterionIds,
                        unscoredCriterionIds);
                }
                else
                {
                    pagedResult = await _applicationRepository.GetJobCandidatesPagedAsync(
                        query.JobId,
                        query.JobTimeSlotId,
                        query.Status,
                        query.Keyword,
                        requiredCriterionIds.ToList(),
                        true,
                        query.AiScreeningStatus,
                        pageNumber,
                        pageSize,
                        cancellationToken,
                        query.JobRecurringShiftId,
                        null,
                        sort,
                        scoringSettings,
                        generalCriterionIds,
                        unscoredCriterionIds);
                }
            }
            else
            {
                var combinedIds = new HashSet<long>(selectedCriterionIds);
                combinedIds.UnionWith(requiredCriterionIds);
                bool effectiveMatchAll = requiredCriterionIds.Count > 0 && selectedCriterionIds.Count == 0
                    ? true
                    : matchAllCriteria;
                IReadOnlyCollection<long>? criterionFilterList = combinedIds.Count > 0
                    ? combinedIds.ToList()
                    : null;

                pagedResult = await _applicationRepository.GetJobCandidatesPagedAsync(
                    query.JobId,
                    query.JobTimeSlotId,
                    query.Status,
                    query.Keyword,
                    criterionFilterList,
                    effectiveMatchAll,
                    query.AiScreeningStatus,
                    pageNumber,
                    pageSize,
                    cancellationToken,
                    query.JobRecurringShiftId,
                    null,
                    sort,
                    scoringSettings,
                    generalCriterionIds,
                    unscoredCriterionIds);
            }
            var (applications, totalCount) = pagedResult;

            if (applications.Count == 0)
            {
                var emptyPaginated = new PaginatedResult<RecruiterCandidateSummaryDto>(
                    Array.Empty<RecruiterCandidateSummaryDto>(), totalCount, pageNumber, pageSize);
                return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(emptyPaginated);
            }

            var seekerIds = applications.Select(a => a.JobSeekerId).Distinct().ToList();
            var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(seekerIds, cancellationToken);
            
            var nowUtc = DateTime.UtcNow;
            var totalJobCriteriaCount = job.JobCandidateCriteria.Count;

            var capacityBySlotId = applications
                .Where(a => a.JobTimeSlot is not null)
                .Select(a => a.JobTimeSlot!)
                .DistinctBy(s => s.Id)
                .ToDictionary(s => s.Id, s => s.GetCapacityStats(nowUtc));

            var capacityByRecurringShiftId = applications
                .Where(a => a.JobRecurringShift is not null)
                .Select(a => a.JobRecurringShift!)
                .DistinctBy(s => s.Id)
                .ToDictionary(s => s.Id, s => s.GetCapacityStats(nowUtc));

            var jobConfirmedCount = job.Applications?.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed) ?? 0;
            var jobActiveOfferedCount = job.Applications?.Count(a => a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc)) ?? 0;

            var dtos = applications.Select(a =>
            {
                (int ConfirmedCount, int ActiveOfferedCount, int AvailableVacancies) cap;
                int vacancies;
                DateOnly workDate;
                TimeSpan startTime;
                TimeSpan endTime;
                DateTime? workStartsAtUtc = null;
                DateTime? workEndsAtUtc = null;
                DateTime? firstShiftEndsAtUtc = null;
                DateTime? projectDeadline = null;

                if (a.JobRecurringShiftId.HasValue && capacityByRecurringShiftId.TryGetValue(a.JobRecurringShiftId.Value, out var recCap))
                {
                    cap = recCap;
                    vacancies = a.JobRecurringShift?.Vacancies ?? 0;
                    workDate = a.JobRecurringShift?.StartDate ?? DateOnly.MinValue;
                    startTime = a.JobRecurringShift?.StartTime ?? TimeSpan.Zero;
                    endTime = a.JobRecurringShift?.EndTime ?? TimeSpan.Zero;
                    if (a.JobRecurringShift is not null)
                    {
                        var window = VietnamTimeHelper.GetRecurringShiftWindowUtc(a.JobRecurringShift);
                        workStartsAtUtc = window?.StartUtc;
                        workEndsAtUtc = window?.EndUtc;
                        firstShiftEndsAtUtc = VietnamTimeHelper.GetRecurringFirstShiftEndUtc(a.JobRecurringShift);
                    }
                }
                else if (a.JobTimeSlotId.HasValue && capacityBySlotId.TryGetValue(a.JobTimeSlotId.Value, out var slotCap))
                {
                    cap = slotCap;
                    vacancies = a.JobTimeSlot?.Vacancies ?? 0;
                    workDate = a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue;
                    startTime = a.JobTimeSlot?.StartTime ?? TimeSpan.Zero;
                    endTime = a.JobTimeSlot?.EndTime ?? TimeSpan.Zero;
                    if (a.JobTimeSlot is not null)
                    {
                        var interval = VietnamTimeHelper.GetShiftIntervalUtc(a.JobTimeSlot.WorkDate, a.JobTimeSlot.StartTime, a.JobTimeSlot.EndTime);
                        workStartsAtUtc = interval.StartUtc;
                        workEndsAtUtc = interval.EndUtc;
                        firstShiftEndsAtUtc = interval.EndUtc;
                    }
                }
                else if (job.JobType == JobType.ProjectDeadline || a.Job?.JobType == JobType.ProjectDeadline)
                {
                    cap = (jobConfirmedCount, jobActiveOfferedCount, Math.Max(0, job.Vacancies - (jobConfirmedCount + jobActiveOfferedCount)));
                    vacancies = job.Vacancies;
                    projectDeadline = (a.Job ?? job).Deadline;
                    workDate = projectDeadline.HasValue
                        ? DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(projectDeadline.Value))
                        : DateOnly.MinValue;
                    startTime = TimeSpan.Zero;
                    endTime = TimeSpan.Zero;
                }
                else
                {
                    cap = (0, 0, 0);
                    vacancies = 0;
                    workDate = DateOnly.MinValue;
                    startTime = TimeSpan.Zero;
                    endTime = TimeSpan.Zero;
                }

                reputationMap.TryGetValue(a.JobSeekerId, out var rep);

                var aiStatus = AiScreeningStatusNames.For(a, totalJobCriteriaCount > 0);
                var resultsByCriterionId = a.ApplicationCriteriaResults
                    .GroupBy(cr => cr.CriterionId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EvaluatedAtUtc).First());
                var matchPercentage = CandidateMatchPercentage.Calculate(
                    a.AiScreeningTask?.Status, job.JobCandidateCriteria, resultsByCriterionId, scoringSettings,
                    generalCriterionIds);

                var criteriaBadges = job.JobCandidateCriteria
                    .OrderBy(c => c.Id)
                    .Select(c =>
                    {
                        var badgeStatus = resultsByCriterionId.TryGetValue(c.Id, out var res)
                            // An answer the AI gave before a criterion was left to the recruiter is not shown.
                            ? unscoredCriterionIds.Contains(c.Id) ? "UNKNOWN" : CandidateScoringRules.GetCriterionMatchStatus(
                                res, generalCriterionIds.Contains(c.Id), scoringSettings.GeneralCriterionPassThreshold) switch
                            {
                                CriteriaMatchStatus.Match => "MATCH",
                                CriteriaMatchStatus.NoMatch => "NO_MATCH",
                                _ => "UNKNOWN"
                            }
                            : "UNPROCESSED";

                        return new CandidateCriterionBadgeDto
                        {
                            CriterionId = c.Id,
                            CriterionName = c.CriterionName,
                            IsRequired = c.IsRequired,
                            MatchStatus = badgeStatus,
                            EvaluatedBy = evaluators[c.Id].ToString().ToUpperInvariant()
                        };
                    })
                    .ToList();

                return new RecruiterCandidateSummaryDto
                {
                    ApplicationId = a.Id,
                    JobId = a.JobId,
                    JobTimeSlotId = a.JobTimeSlotId,
                    JobRecurringShiftId = a.JobRecurringShiftId,
                    RecurringShiftName = a.JobRecurringShift?.ShiftName,
                    RecurringDaysOfWeek = a.JobRecurringShift?.DaysOfWeek,
                    JobType = (a.Job ?? job).JobType,
                    WorkDate = workDate,
                    StartTime = startTime,
                    EndTime = endTime,
                    Deadline = projectDeadline,
                    WorkStartsAtUtc = workStartsAtUtc,
                    WorkEndsAtUtc = workEndsAtUtc,
                    FirstShiftEndsAtUtc = firstShiftEndsAtUtc,

                    // Thong ke suc chua ca lam
                    ShiftVacancies = vacancies,
                    ShiftConfirmedCount = cap.ConfirmedCount,
                    ShiftActiveOfferedCount = cap.ActiveOfferedCount,

                    // Thong tin ung vien
                    JobSeekerId = a.JobSeekerId,
                    FullName = a.JobSeeker?.User?.FullName ?? a.JobSeeker?.User?.Username ?? string.Empty,
                    Email = ApplicationContactPolicy.CanView(a.Status) ? a.JobSeeker?.User?.Email : null,
                    PhoneNumber = ApplicationContactPolicy.CanView(a.Status) ? a.JobSeeker?.User?.PhoneNumber : null,
                    AvatarUrl = a.JobSeeker?.User?.AvatarUrl,
                    Skills = a.JobSeeker?.JobSeekerSkills
                        .Where(s => s.Skill != null)
                        .Select(s => s.Skill.Name)
                        .OrderBy(n => n)
                        .ToList() ?? new List<string>(),

                    // Lich su lam viec va uy tin
                    AverageRating = rep.AverageRating,
                    TotalReviewsCount = rep.TotalReviews,
                    CompletedShiftsCount = rep.CompletedCount,
                    NoShowCount = rep.NoShowCount,

                    // Trang thai don ung tuyen va thoi han Offer
                    Status = a.Status,
                    StatusReason = a.StatusReason,
                    HasCvSnapshot = !string.IsNullOrWhiteSpace(a.CvSnapshotUrl),
                    AppliedAtUtc = a.AppliedAtUtc,
                    OfferedAtUtc = ApplicationWorkMapping.AsUtc(a.OfferedAtUtc),
                    OfferExpiresAtUtc = ApplicationWorkMapping.AsUtc(a.OfferExpiresAtUtc),
                    ConfirmedAtUtc = ApplicationWorkMapping.AsUtc(a.ConfirmedAtUtc),
                    CompletedAtUtc = a.CompletedAtUtc,

                    // Ai Screening
                    AiScreeningStatus = aiStatus,
                    AiMatchPercentage = matchPercentage,
                    AiScreeningRecommendation = CandidateMatchPercentage.GetRecommendation(
                        a.AiScreeningTask?.Status, matchPercentage, job.JobCandidateCriteria, resultsByCriterionId,
                        scoringSettings, generalCriterionIds),
                    MatchedCriteriaCount = criteriaBadges.Count(badge => badge.MatchStatus == "MATCH"),
                    TotalCriteriaCount = totalJobCriteriaCount - unscoredCriterionIds.Length,
                    CriteriaResults = criteriaBadges,
                    HasReview = a.Review != null,
                    IsRemote = (a.Job ?? job).IsRemote,
                    IsReviewEligible = CandidateReviewPolicy.IsReviewEligible((a.Job ?? job).JobType, (a.Job ?? job).IsRemote),
                    ReviewDeadlineUtc = CandidateReviewPolicy.IsReviewEligible((a.Job ?? job).JobType, (a.Job ?? job).IsRemote)
                        ? CandidateReviewPolicy.GetSubmissionDeadlineUtc(a.CompletedAtUtc)
                        : null,
                    CanSubmitReview = CandidateReviewPolicy.CanSubmitReview(
                        (a.Job ?? job).JobType,
                        (a.Job ?? job).IsRemote,
                        a.Status,
                        a.Review != null,
                        a.CompletedAtUtc,
                        nowUtc)
                };
            }).ToList();

            var paginated = new PaginatedResult<RecruiterCandidateSummaryDto>(dtos, totalCount, pageNumber, pageSize);
            return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(paginated);
        }
    }
}
