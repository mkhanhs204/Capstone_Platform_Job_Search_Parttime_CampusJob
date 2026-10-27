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
using System.Text;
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

        public async Task<Result<PaginatedResult<RecruiterCandidateSummaryDto>>>HandleAsync(GetJobCandidatesQuery query, CancellationToken cancellationToken = default)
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
            if(query.JobTimeSlotId.HasValue && !job.JobTimeSlots.Any(s=> s.Id == query.JobTimeSlotId.Value))
                throw new AppException(ErrorCode.JobShiftNotFound);
            var (applications, totalCount) = await _applicationRepository.GetJobCandidatesPagedAsync(
                query.JobId,
                query.JobTimeSlotId,
                query.Status,
                query.Keyword,
                pageNumber,
                pageSize,
                cancellationToken);

            if(applications.Count == 0)
            {
                var emptyPaginated = new PaginatedResult<RecruiterCandidateSummaryDto>(
                Array.Empty<RecruiterCandidateSummaryDto>(), totalCount, pageNumber, pageSize);
                return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(emptyPaginated);
            }

            var seekerIds = applications.Select(a=>a.JobSeekerId).Distinct().ToList();
            var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(seekerIds, cancellationToken);
            
            var nowUtc = DateTime.UtcNow;
            var totalJobCriteriaCount = job.JobCandidateCriteria.Count;
            
            var dtos = applications.Select(a =>
            {
                var shiftApps = a.JobTimeSlot?.Applications ?? Array.Empty<Domain.Entities.Application>();
                var confirmedCount = shiftApps.Count(sa => sa.Status == ApplicationStatus.Confirmed || sa.Status == ApplicationStatus.Completed);
                var activeOfferedCount = shiftApps.Count(sa => sa.Status == ApplicationStatus.Offered && (!sa.OfferExpiresAtUtc.HasValue||sa.OfferExpiresAtUtc.Value > nowUtc));
                reputationMap.TryGetValue(a.JobSeekerId, out var rep);

                var aiStatus = totalJobCriteriaCount == 0 ? "NOT_REQUIRED" : a.AiScreeningTask?.Status.ToString().ToUpperInvariant() ?? "PENDING";
                var matchedCount = a.ApplicationCriteriaResults.Count(cr => cr.MatchStatus == CriteriaMatchStatus.Match);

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
                    ShiftConfirmedCount = confirmedCount,
                    ShiftActiveOfferedCount = activeOfferedCount,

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
                    HasReview = a.Review != null
                };
            }).ToList();

            var paginated = new PaginatedResult<RecruiterCandidateSummaryDto>(dtos, totalCount, pageNumber, pageSize);
            return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(paginated);

        }
    }
}
