using CampusJob.Domain.Rules;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Commands.ModerationJobContent
{
    public class ModerationJobContentHandler
    {
        private readonly IModerationRepository _moderationRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ModerationJobContentValidator _validator;

        public ModerationJobContentHandler(
            IModerationRepository moderationRepository,
            IUnitOfWork unitOfWork,
            ModerationJobContentValidator validator)
        {
            _moderationRepository = moderationRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
        }
        public async Task<Result<long>> HandleAsync(long jobId,ModerationJobContentCommand command,string currentUserId,bool isManager,
        CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new AppException(
                    ErrorCode.AuthenticationRequired);
            }

            if (!isManager)
            {
                throw new AppException(
                    ErrorCode.ModerationForbidden);
            }
            var (action, expectedVersion) = _validator.Validate(command);
            var newStatus = action == ModerationActionAction.Approve
                ? JobManagerModerationStatus.Approved
                : JobManagerModerationStatus.Rejected;

            var job = await _moderationRepository.GetJobForModerationAsync(jobId, cancellationToken);
            if (job is null)
            {
                throw new AppException(ErrorCode.JobNotFound);
            }
            if (job.ManagerModerationStatus != JobManagerModerationStatus.Pending|| job.Version != expectedVersion)
            {
                throw new AppException(ErrorCode.ConcurrencyConflict);
            }
            var previousStatus = job.ManagerModerationStatus;
            job.ManagerModerationStatus = newStatus;
            var nowUtc = DateTime.UtcNow;
            if (newStatus == JobManagerModerationStatus.Approved && job.FeaturedScore <= 0 && JobPublicationRules.IsPublic(job, nowUtc))
            {
                job.FeaturedScore = FeaturedJobScoring.Compute(
                    new FeaturedJobScoringInput(
                        job.Urgent,
                        job.CreatedAtUtc,
                        ValidApplicationCount: 0,
                        SaveCount: 0,
                        ViewCount: job.ViewCount,
                        HasAvailableShift: true,
                        RecruiterIsVerified: job.Recruiter?.IsVerified ?? false,
                        ConfirmedReportCount: 0,
                        PendingReportCount: 0),
                    nowUtc,
                    new FeaturedJobScoringWeights());
                job.FeaturedScoreUpdatedAtUtc = nowUtc;
            }
            var moderation = new ModerationAction
            {
                ModeratorId = currentUserId,
                ReportId = null,
                ContentType = ModerationActionContentType.Job,
                TargetId = job.Id.ToString(CultureInfo.InvariantCulture),
                Action = action,
                Reason = command.Reason?.Trim(),
                PreviousStatus = previousStatus.ToString(),
                NewStatus = newStatus.ToString(),
                CreatedAtUtc = DateTime.UtcNow
            };
            await _moderationRepository.CreateModerationActionAsync(moderation, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result<long>.Success(job.Id);
        }
    }
}
