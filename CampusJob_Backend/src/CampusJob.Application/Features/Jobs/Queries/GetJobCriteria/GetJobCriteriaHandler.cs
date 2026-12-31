using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobCriteria
{
    public class GetJobCriteriaHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly ICandidateScoringSettingsRepository _scoringSettingsRepository;

        public GetJobCriteriaHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository,
            ICandidateScoringSettingsRepository scoringSettingsRepository)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _scoringSettingsRepository = scoringSettingsRepository;
        }

        public async Task<Result<JobCriteriaManagementDto>> HandleAsync(
        GetJobCriteriaQuery query,
        CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);
            JobPostingValidationRules.EnsurePositiveJobId(query.JobId);
            var job = await _jobRepository.GetWithDetailsByIdAsync(query.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);
            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);
            var settings = job.JobCandidateCriteria.Count == 0
                ? CandidateScoringSettings.Default
                : await _scoringSettingsRepository.GetAsync(cancellationToken);
            return Result<JobCriteriaManagementDto>.Success(MapToDto(job, settings.GeneralCriterionPassThreshold));
        }
        public static JobCriteriaManagementDto MapToDto(
            Job job, int generalCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold)
        {
            var totalApps = job.Applications.Count;
            var isStatusClosedOrExpired = job.Status is JobStatus.Closed or JobStatus.Expired
                || (job.Status == JobStatus.Open && job.ExpiredAtUtc.HasValue && job.ExpiredAtUtc.Value <= DateTime.UtcNow);
            var isModerationRejected = job.ManagerModerationStatus == JobManagerModerationStatus.Rejected
                || job.AiModerationStatus == JobAiModerationStatus.Rejected;
            var isLocked = totalApps > 0 || isStatusClosedOrExpired || isModerationRejected;
            string? lockReason = null;
            if (isModerationRejected)
            {
                lockReason = "Tin tuyển dụng đã bị từ chối kiểm duyệt nên không thể chỉnh sửa tiêu chí sàng lọc AI.";
            }
            else if (isStatusClosedOrExpired)
            {
                lockReason = "Tin tuyển dụng đã đóng hoặc đã hết hạn nên không thể chỉnh sửa tiêu chí sàng lọc AI.";
            }
            else if (totalApps > 0)
            {
                lockReason = "Bộ tiêu chí AI đã được khóa cố định vì tin tuyển dụng đã có ứng viên nộp hồ sơ.";
            }
            // Gom ket qua danh gia AI tren cac don ung tuyen cua Job theo CriterionId
            var allResultsByCriterionId = job.Applications
                .SelectMany(a => a.ApplicationCriteriaResults)
                .GroupBy(r => r.CriterionId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var generalCriterionIds = CandidateScoringRules.GetGeneralCriterionIds(job);
            var criteriaDtos = job.JobCandidateCriteria
                .OrderBy(c => c.Id)
                .Select(c =>
                {
                    allResultsByCriterionId.TryGetValue(c.Id, out var results);
                    var isGeneral = generalCriterionIds.Contains(c.Id);
                    var forRecruiter = PersonalCriterionClassifier.Classify(c).Evaluator == CriterionEvaluator.Recruiter;
                    var statuses = results?.ToLookup(result => forRecruiter
                        ? CriteriaMatchStatus.Unknown
                        : CandidateScoringRules.GetCriterionMatchStatus(result, isGeneral, generalCriterionPassThreshold));
                    return new JobCriterionStatsItemDto
                    {
                        Id = c.Id,
                        CriterionName = c.CriterionName,
                        CriterionValue = c.CriterionValue,
                        IsRequired = c.IsRequired,
                        MatchedCount = statuses?[CriteriaMatchStatus.Match].Count() ?? 0,
                        NoMatchCount = statuses?[CriteriaMatchStatus.NoMatch].Count() ?? 0,
                        UnknownCount = statuses?[CriteriaMatchStatus.Unknown].Count() ?? 0
                    };
                })
                .ToList();
            return new JobCriteriaManagementDto
            {
                JobId = job.Id,
                JobStatus = job.Status.ToString().ToUpperInvariant(),
                TotalApplicationsCount = totalApps,
                IsLocked = isLocked,
                LockReason = lockReason,
                AiModerationStatus = job.AiModerationStatus.ToString().ToUpperInvariant(),
                ManagerModerationStatus = job.ManagerModerationStatus switch
                {
                    JobManagerModerationStatus.NotRequired => "NOT_REQUIRED",
                    JobManagerModerationStatus.Pending => "PENDING",
                    JobManagerModerationStatus.Approved => "APPROVED",
                    JobManagerModerationStatus.ChangesRequested => "CHANGES_REQUESTED",
                    JobManagerModerationStatus.Rejected => "REJECTED",
                    _ => job.ManagerModerationStatus.ToString().ToUpperInvariant(),
                },
                Criteria = criteriaDtos
            };
        }
    }
}

