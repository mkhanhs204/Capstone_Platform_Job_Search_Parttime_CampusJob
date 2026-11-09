using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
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

        public GetJobCandidatesHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository,
            IApplicationRepository applicationRepository)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _applicationRepository = applicationRepository;
        }

        public async Task<Result<PaginatedResult<RecruiterCandidateSummaryDto>>> HandleAsync(GetJobCandidatesQuery query, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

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

            // Kiem tra va chuan hoa bo loc tieu chi AI 
            var normalizedMatchMode = string.IsNullOrWhiteSpace(query.MatchMode)
                ? "AND"
                : query.MatchMode.Trim().ToUpperInvariant();

            if (normalizedMatchMode is not ("AND" or "OR"))
                throw new AppException(ErrorCode.InvalidAiMatchFilterMode);

            bool matchAllCriteria = normalizedMatchMode == "AND";
            var effectiveCriterionIds = new HashSet<long>();

            if (query.MatchedCriterionIds is { Count: > 0 })
            {
                var jobCriterionIds = job.JobCandidateCriteria.Select(c => c.Id).ToHashSet();
                foreach (var criterionId in query.MatchedCriterionIds)
                {
                    if (!jobCriterionIds.Contains(criterionId))
                        throw new AppException(ErrorCode.JobCriterionNotFound);

                    effectiveCriterionIds.Add(criterionId);
                }
            }

            if (query.OnlyRequiredCriteriaMatched == true)
            {
                foreach (var reqCriterion in job.JobCandidateCriteria.Where(c => c.IsRequired))
                {
                    effectiveCriterionIds.Add(reqCriterion.Id);
                }
            }

            IReadOnlyCollection<long>? criterionFilterList = effectiveCriterionIds.Count > 0
                ? effectiveCriterionIds.ToList()
                : null;

            var (applications, totalCount) = await _applicationRepository.GetJobCandidatesPagedAsync(
                query.JobId,
                query.JobTimeSlotId,
                query.Status,
                query.Keyword,
                criterionFilterList,
                matchAllCriteria,
                query.AiScreeningStatus,
                pageNumber,
                pageSize,
                cancellationToken);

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

            var dtos = applications.Select(a =>
            {
                capacityBySlotId.TryGetValue(a.JobTimeSlotId, out var cap);
                reputationMap.TryGetValue(a.JobSeekerId, out var rep);

                var aiStatus = totalJobCriteriaCount == 0 ? "NOT_REQUIRED" : a.AiScreeningTask?.Status.ToString().ToUpperInvariant() ?? "PENDING";
                var matchedCount = a.ApplicationCriteriaResults.Count(cr => cr.MatchStatus == CriteriaMatchStatus.Match);

                var resultsByCriterionId = a.ApplicationCriteriaResults
                    .GroupBy(cr => cr.CriterionId)
                    .ToDictionary(g => g.Key, g => g.First());

                var criteriaBadges = job.JobCandidateCriteria
                    .OrderBy(c => c.Id)
                    .Select(c =>
                    {
                        var badgeStatus = resultsByCriterionId.TryGetValue(c.Id, out var res)
                            ? res.MatchStatus switch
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
                            MatchStatus = badgeStatus
                        };
                    })
                    .ToList();

                return new RecruiterCandidateSummaryDto
                {
                    ApplicationId = a.Id,
                    JobId = a.JobId,
                    JobTimeSlotId = a.JobTimeSlotId,
                    WorkDate = a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
                    StartTime = a.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
                    EndTime = a.JobTimeSlot?.EndTime ?? TimeSpan.Zero,

                    // Thong ke suc chua ca lam
                    ShiftVacancies = a.JobTimeSlot?.Vacancies ?? 0,
                    ShiftConfirmedCount = cap.ConfirmedCount,
                    ShiftActiveOfferedCount = cap.ActiveOfferedCount,

                    // Thong tin ung vien
                    JobSeekerId = a.JobSeekerId,
                    FullName = a.JobSeeker?.User?.FullName ?? a.JobSeeker?.User?.Username ?? string.Empty,
                    Email = a.JobSeeker?.User?.Email,
                    PhoneNumber = a.JobSeeker?.User?.PhoneNumber,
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
                    OfferedAtUtc = a.OfferedAtUtc,
                    OfferExpiresAtUtc = a.OfferExpiresAtUtc,
                    ConfirmedAtUtc = a.ConfirmedAtUtc,
                    CompletedAtUtc = a.CompletedAtUtc,

                    // Ai Screening
                    AiScreeningStatus = aiStatus,
                    MatchedCriteriaCount = matchedCount,
                    TotalCriteriaCount = totalJobCriteriaCount,
                    CriteriaResults = criteriaBadges,
                    HasReview = a.Review != null
                };
            }).ToList();

            var paginated = new PaginatedResult<RecruiterCandidateSummaryDto>(dtos, totalCount, pageNumber, pageSize);
            return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(paginated);
        }
    }
}
