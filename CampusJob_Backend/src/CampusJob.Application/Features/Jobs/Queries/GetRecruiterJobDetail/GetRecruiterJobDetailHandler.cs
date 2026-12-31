using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail
{
    public class GetRecruiterJobDetailHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;


        public GetRecruiterJobDetailHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
        }

        public async Task<Result<RecruiterJobDetailDto>>HandleAsync (GetRecruiterJobDetailQuery query, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired); 

            JobPostingValidationRules.EnsurePositiveJobId(query.JobId);

            var job = await _jobRepository.GetWithDetailsByIdAsync(query.JobId, cancellationToken);
            if(job is null)
                throw new AppException(ErrorCode.JobNotFound);

            // Kiem tra quyen so huu
            if(!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            var moderation = await ResolveModerationContextAsync(_jobRepository, job, cancellationToken);

            return Result<RecruiterJobDetailDto>.Success(MapToDetailDto(job, moderation));
        }

        public sealed record RecruiterJobModerationContext(
            string? ModerationReason = null,
            string? ModerationReasonSource = null,
            string? AiModerationReason = null,
            string? ManagerModerationNote = null,
            bool IsResubmittedAfterChangesRequested = false);

        public static async Task<RecruiterJobModerationContext> ResolveModerationContextAsync(
            IJobRepository jobRepository,
            Job job,
            CancellationToken cancellationToken = default)
        {
            if (job.ManagerModerationStatus == JobManagerModerationStatus.Approved ||
                (job.ManagerModerationStatus == JobManagerModerationStatus.NotRequired &&
                 job.AiModerationStatus == JobAiModerationStatus.Approved))
            {
                return new RecruiterJobModerationContext();
            }

            var aiSummary = job.AiModerationStatus is JobAiModerationStatus.Flagged
                or JobAiModerationStatus.Rejected
                or JobAiModerationStatus.Pending
                ? JobAiModeration.ExtractSummary(job.AiModerationResultJson)
                : null;

            if (job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested)
            {
                var latestAction = await jobRepository.GetLatestModerationActionAsync(job.Id, cancellationToken);
                var managerNote = !IsStatus(latestAction?.NewStatus, JobManagerModerationStatus.Approved)
                    ? TrimOrNull(latestAction?.Reason)
                    : null;

                return new RecruiterJobModerationContext(
                    ModerationReason: managerNote,
                    ModerationReasonSource: managerNote is not null ? "MANAGER" : null,
                    AiModerationReason: aiSummary,
                    ManagerModerationNote: managerNote,
                    IsResubmittedAfterChangesRequested: false);
            }

            if (job.ManagerModerationStatus == JobManagerModerationStatus.Rejected)
            {
                var latestAction = await jobRepository.GetLatestModerationActionAsync(job.Id, cancellationToken);
                var managerNote = !IsStatus(latestAction?.NewStatus, JobManagerModerationStatus.Approved)
                    ? TrimOrNull(latestAction?.Reason)
                    : null;
                var primary = managerNote ?? aiSummary;
                var source = managerNote is not null ? "MANAGER" : (aiSummary is not null ? "AI" : null);

                return new RecruiterJobModerationContext(
                    ModerationReason: primary,
                    ModerationReasonSource: source,
                    AiModerationReason: aiSummary,
                    ManagerModerationNote: managerNote,
                    IsResubmittedAfterChangesRequested: false);
            }

            if (job.ManagerModerationStatus == JobManagerModerationStatus.Pending)
            {
                var latestAction = await jobRepository.GetLatestModerationActionAsync(job.Id, cancellationToken);
                var isResubmitted = IsStatus(latestAction?.NewStatus, JobManagerModerationStatus.ChangesRequested);

                if (isResubmitted)
                {
                    var managerNote = TrimOrNull(latestAction?.Reason);
                    return new RecruiterJobModerationContext(
                        ModerationReason: managerNote,
                        ModerationReasonSource: managerNote is not null ? "MANAGER" : null,
                        AiModerationReason: null,
                        ManagerModerationNote: managerNote,
                        IsResubmittedAfterChangesRequested: true);
                }

                return new RecruiterJobModerationContext(
                    ModerationReason: aiSummary,
                    ModerationReasonSource: aiSummary is not null ? "AI" : null,
                    AiModerationReason: aiSummary,
                    ManagerModerationNote: null,
                    IsResubmittedAfterChangesRequested: false);
            }

            if (job.AiModerationStatus is JobAiModerationStatus.Flagged or JobAiModerationStatus.Rejected)
            {
                if (aiSummary is not null)
                {
                    return new RecruiterJobModerationContext(
                        ModerationReason: aiSummary,
                        ModerationReasonSource: "AI",
                        AiModerationReason: aiSummary,
                        ManagerModerationNote: null,
                        IsResubmittedAfterChangesRequested: false);
                }

                var latestAction = await jobRepository.GetLatestModerationActionAsync(job.Id, cancellationToken);
                var fallbackReason = !IsStatus(latestAction?.NewStatus, JobManagerModerationStatus.Approved)
                    ? TrimOrNull(latestAction?.Reason)
                    : null;
                return new RecruiterJobModerationContext(
                    ModerationReason: fallbackReason,
                    ModerationReasonSource: fallbackReason is not null ? "MANAGER" : null,
                    AiModerationReason: null,
                    ManagerModerationNote: fallbackReason,
                    IsResubmittedAfterChangesRequested: false);
            }

            return new RecruiterJobModerationContext();
        }

        private static bool IsStatus(string? value, JobManagerModerationStatus expected)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var normalized = new string(value.Where(char.IsLetter).ToArray());
            return string.Equals(normalized, expected.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        private static string? TrimOrNull(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public static RecruiterJobDetailDto MapToDetailDto(Job job, string? moderationReason = null)
            => MapToDetailDto(job, new RecruiterJobModerationContext(ModerationReason: moderationReason));

        public static RecruiterJobDetailDto MapToDetailDto(Job job, RecruiterJobModerationContext? moderation)
        {
            var nowUtc = DateTime.UtcNow;

            var shifts = job.JobTimeSlots
                .OrderBy(s => s.WorkDate)
                .ThenBy(s => s.StartTime)
                .Select(s =>
                {
                    var totalApps = s.Applications.Count;
                    var confirmedCount = s.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);
                    var activeOfferedCount = s.Applications.Count(a => a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));

                    return new JobTimeSlotDetailDto
                    {
                        Id = s.Id,
                        WorkDate = s.WorkDate,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        Vacancies = s.Vacancies,
                        TotalApplications = totalApps,
                        ConfirmedCount = confirmedCount,
                        ActiveOfferedCount = activeOfferedCount,
                        HasApplications = totalApps > 0
                    };
                }).ToList();

            var recurringShifts = (job.RecurringShifts ?? Array.Empty<JobRecurringShift>())
                .OrderBy(r => r.StartDate)
                .ThenBy(r => r.StartTime)
                .Select(r =>
                {
                    var (confirmed, activeOffered, available) = r.GetCapacityStats(nowUtc);
                    return new JobRecurringShiftDto(
                        r.Id,
                        r.JobId,
                        r.ShiftName,
                        r.DaysOfWeek,
                        r.StartTime,
                        r.EndTime,
                        r.StartDate,
                        r.EndDate,
                        r.Vacancies,
                        confirmed,
                        activeOffered,
                        available,
                        r.Applications.Count
                    );
                }).ToList();

            var totalApplications = job.Applications.Count;
            var totalConfirmed = job.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);

            var criteria = job.JobCandidateCriteria
                .OrderBy(c => c.Id)
                .Select(c=>new JobCandidateCriterionDetailDto
                {
                    Id = c.Id,
                    CriterionName = c.CriterionName,
                    CriterionValue = c.CriterionValue,
                    IsRequired = c.IsRequired,
                    EvaluatedBy = PersonalCriterionClassifier.Classify(c).Evaluator.ToString().ToUpperInvariant()
                }).ToList();

            return new RecruiterJobDetailDto
            {
                Id = job.Id,
                RecruiterId = job.RecruiterId,
                CategoryId = job.CategoryId,
                CategoryName = job.Category?.Name ?? String.Empty,
                Title = job.Title,
                Description = job.Description,
                Requirements = job.Requirements,
                CoverImageUrl = job.CoverImageUrl,
                Urgent = job.Urgent,
                Address = job.Address,
                Latitude = job.Location?.Y ?? 0,
                Longitude = job.Location?.X ?? 0,
                LocationSource = job.LocationSource,
                LocationConfirmedAtUtc = job.LocationConfirmedAtUtc.HasValue ? DateTime.SpecifyKind(job.LocationConfirmedAtUtc.Value, DateTimeKind.Utc) : null,
                ProvinceCode = job.ProvinceCode,
                WardCode = job.WardCode,
                LegacyDistrictCode = job.LegacyDistrictCode,
                Salary = job.Salary,
                SalaryType = job.SalaryType,
                Status = job.Status,
                IsHidden = job.IsHidden,
                AiModerationStatus = job.AiModerationStatus,
                AiConfidenceScore = job.AiConfidenceScore,
                ManagerModerationStatus = job.ManagerModerationStatus,
                ModerationReason = moderation?.ModerationReason,
                ModerationReasonSource = moderation?.ModerationReasonSource,
                AiModerationReason = moderation?.AiModerationReason,
                ManagerModerationNote = moderation?.ManagerModerationNote,
                IsResubmittedAfterChangesRequested = moderation?.IsResubmittedAfterChangesRequested ?? false,
                CreatedAtUtc = DateTime.SpecifyKind(job.CreatedAtUtc, DateTimeKind.Utc),
                ExpiredAtUtc = job.ExpiredAtUtc.HasValue ? DateTime.SpecifyKind(job.ExpiredAtUtc.Value, DateTimeKind.Utc) : null,
                JobType = job.JobType,
                Vacancies = job.Vacancies,
                Deadline = job.Deadline.HasValue ? DateTime.SpecifyKind(job.Deadline.Value, DateTimeKind.Utc) : null,
                IsRemote = job.IsRemote,
                TotalApplications = totalApplications,
                TotalConfirmed = totalConfirmed,
                RecurringShifts = recurringShifts,
                Shifts = shifts,
                CandidateCriteria = criteria
            };
        }
    }
}
