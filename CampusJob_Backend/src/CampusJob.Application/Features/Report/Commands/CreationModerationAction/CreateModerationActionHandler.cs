using System;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System.Globalization;

namespace CampusJob.Application.Features.Report.Commands.CreationModerationAction
{
    public sealed class CreateModerationActionHandler
    {
        private readonly IReportRepository _reportRepository;
        public readonly IModerationRepository _moderationRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly CreateModerationActionValidate _validator;

        public CreateModerationActionHandler(IReportRepository reportRepository, IUnitOfWork unitOfWork,
            CreateModerationActionValidate validator, IModerationRepository moderationRepository)
        {
            _reportRepository = reportRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _moderationRepository = moderationRepository;
        }

        public async Task<Result<long>> HandleAsync(long reportId, CreateModerationActionCommand command, string currentUserId,
            CancellationToken cancellationToken = default)
        {
            AuthenticationRules.RequireUser(currentUserId);

            _validator.Validate(command);

            var report = await _reportRepository.GetByIdAsync(reportId, cancellationToken);
            if (report is null)
            {
                throw new AppException(ErrorCode.ReportNotFound);
            }

            var contentType = report.TargetType switch
            {
                ReportTargetType.Job => ModerationActionContentType.Job,
                ReportTargetType.Post => ModerationActionContentType.Post,
                ReportTargetType.Comment => ModerationActionContentType.Comment,
                ReportTargetType.Review => ModerationActionContentType.Review,
                ReportTargetType.User => ModerationActionContentType.User,
                ReportTargetType.Application => ModerationActionContentType.User,
                _ => throw new AppException(ErrorCode.ReportTargetTypeInvalid)
            };

            var (targetId, previousStatus, newStatus) = await ApplyModerationAsync(
                report.TargetType, report.TargetId, command, cancellationToken);

            var moderation = new ModerationAction
            {
                ModeratorId = currentUserId,
                ReportId = report.Id,
                ContentType = contentType,
                TargetId = targetId,
                Action = command.Action,
                Reason = command.Reason,
                PreviousStatus = previousStatus,
                NewStatus = newStatus,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _moderationRepository.CreateModerationActionAsync(moderation, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result<long>.Success(moderation.Id);
        }

        private async Task<(string TargetId, string PreviousStatus, string NewStatus)> ApplyModerationAsync(
            ReportTargetType targetType, string targetId, CreateModerationActionCommand command,
            CancellationToken cancellationToken)
        {
            if (targetType == ReportTargetType.User)
            {
                var user = await _moderationRepository.GetUserForModerationAsync(targetId, cancellationToken)
                    ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                var (previousStatus, newStatus) = ApplyUserModeration(user, command);
                return (user.Id, previousStatus, newStatus);
            }

            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                throw new AppException(ErrorCode.ReportTargetIdInvalid);

            switch (targetType)
            {
                case ReportTargetType.Application:
                {
                    var application = await _moderationRepository.GetApplicationForModerationAsync(id, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    var user = await _moderationRepository.GetUserForModerationAsync(application.JobSeekerId, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    var (previousStatus, newStatus) = ApplyUserModeration(user, command);
                    return (user.Id, previousStatus, newStatus);
                }
                case ReportTargetType.Job:
                {
                    var job = await _moderationRepository.GetJobForModerationAsync(id, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    if (command.Action is ModerationActionAction.Hide or ModerationActionAction.Show)
                    {
                        var (previousStatus, newStatus) = ChangeVisibility(job.IsHidden, command, hidden =>
                        {
                            job.IsHidden = hidden;
                            if (hidden)
                            {
                                job.ManagerModerationStatus = JobManagerModerationStatus.Rejected;
                            }
                            else if (job.ManagerModerationStatus == JobManagerModerationStatus.Rejected)
                            {
                                job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
                            }
                            job.Version = Guid.NewGuid();
                        });
                        return (targetId, previousStatus, newStatus);
                    }

                    var status = command.Action switch
                    {
                        ModerationActionAction.Approve => JobManagerModerationStatus.Approved,
                        ModerationActionAction.Reject => JobManagerModerationStatus.Rejected,
                        _ => throw new AppException(ErrorCode.ModerationActionInvalid)
                    };
                    var jobChange = ChangeStatus(job.ManagerModerationStatus.ToString(), status.ToString(),
                        command.NewStatus, () => job.ManagerModerationStatus = status);
                    return (targetId, jobChange.PreviousStatus, jobChange.NewStatus);
                }
                case ReportTargetType.Post:
                {
                    var post = await _moderationRepository.GetPostForModerationAsync(id, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    var (previousStatus, newStatus) = ChangeVisibility(post.IsHidden, command, hidden =>
                    {
                        post.IsHidden = hidden;
                        post.ModerationStatus = hidden ? PostModerationStatus.Hidden : PostModerationStatus.Passed;
                        if (hidden && !string.IsNullOrWhiteSpace(command.Reason))
                        {
                            post.AiModerationResultJson = System.Text.Json.JsonSerializer.Serialize(new
                            {
                                Status = 4,
                                Summary = command.Reason.Trim(),
                                moderatedAtUtc = DateTime.UtcNow
                            });
                        }
                    });
                    return (targetId, previousStatus, newStatus);
                }
                case ReportTargetType.Comment:
                {
                    var comment = await _moderationRepository.GetCommentForModerationAsync(id, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    var (previousStatus, newStatus) = ChangeVisibility(comment.IsDeleted, command, deleted => comment.IsDeleted = deleted,
                        hiddenStatus: "Deleted");
                    return (targetId, previousStatus, newStatus);
                }
                case ReportTargetType.Review:
                {
                    var review = await _moderationRepository.GetReviewForModerationAsync(id, cancellationToken)
                        ?? throw new AppException(ErrorCode.ReportTargetNotFound);
                    var (previousStatus, newStatus) = ChangeVisibility(review.IsHidden, command, hidden => review.IsHidden = hidden);
                    return (targetId, previousStatus, newStatus);
                }
                default:
                    throw new AppException(ErrorCode.ReportTargetTypeInvalid);
            }
        }

        private (string PreviousStatus, string NewStatus) ApplyUserModeration(
            User user, CreateModerationActionCommand command)
        {
            var status = command.Action switch
            {
                ModerationActionAction.Block => AccountStatus.Blocked,
                ModerationActionAction.Unblock => AccountStatus.Active,
                ModerationActionAction.ChangeAccountStatus => _validator.ParseAccountStatus(command.NewStatus),
                _ => throw new AppException(ErrorCode.ModerationActionInvalid)
            };
            return ChangeStatus(user.AccountStatus.ToString(), status.ToString(), command.NewStatus, () =>
            {
                user.AccountStatus = status;
                user.UpdatedAtUtc = DateTime.UtcNow;
            });
        }

        private (string PreviousStatus, string NewStatus) ChangeVisibility(bool isHidden,
            CreateModerationActionCommand command, Action<bool> updateVisibility, string hiddenStatus = "Hidden")
        {
            var hide = command.Action switch
            {
                ModerationActionAction.Hide => true,
                ModerationActionAction.Show => false,
                _ => throw new AppException(ErrorCode.ModerationActionInvalid)
            };
            return ChangeStatus(isHidden ? hiddenStatus : "Visible", hide ? hiddenStatus : "Visible",
                command.NewStatus, () => updateVisibility(hide));
        }

        private (string PreviousStatus, string NewStatus) ChangeStatus(string previousStatus,
            string newStatus, string? requestedStatus, Action updateStatus)
        {
            _validator.ValidateNewStatus(requestedStatus, newStatus);

            updateStatus();
            return (previousStatus, newStatus);
        }
    }
}
