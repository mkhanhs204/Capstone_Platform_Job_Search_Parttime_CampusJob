using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community.Commands.UpdatePost
{
    public class UpdatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly UpdatePostCommandValidator _validator;
        private readonly AnalyzeContentPostHandler _analyzeContentPostHandler;
        private readonly IModerationNotificationService? _moderationNotificationService;
        private readonly ISystemAudit? _audit;

        public UpdatePostHandler(
            IPostRepository postRepository,
            IUnitOfWork unitOfWork,
            UpdatePostCommandValidator validator,
            AnalyzeContentPostHandler analyzeContentPostHandler,
            IModerationNotificationService? moderationNotificationService = null,
            ISystemAudit? audit = null)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeContentPostHandler = analyzeContentPostHandler;
            _moderationNotificationService = moderationNotificationService;
            _audit = audit;
        }
        public async Task<Result> HandleAsync(long postId,UpdatePostCommand command, string currentUserId,CancellationToken cancellationToken = default)
        {
            AuthenticationRules.RequireUser(currentUserId);
            _validator.Validate(command);

            var post =  await _postRepository.GetByIdAsync(postId, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.UserId!=currentUserId)
            {
                throw new AppException(ErrorCode.PostForbidden);
            }

            var previousStatus = post.ModerationStatus;
            var wasHidden = post.IsHidden;
            var wasUnderModeration = previousStatus is PostModerationStatus.PendingReview
                or PostModerationStatus.Flagged
                or PostModerationStatus.Hidden
                || wasHidden;

            var decision = await _analyzeContentPostHandler.HandleAsync(command.Type!.Value,command.Content!,cancellationToken);
            decision.ApplyTo(post);
            post.Content = command.Content!;
            post.Type = command.Type!.Value;
            post.CreatedAtUtc = DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var nowNeedsModeration = post.ModerationStatus is PostModerationStatus.PendingReview
                or PostModerationStatus.Flagged
                or PostModerationStatus.Hidden
                || post.IsHidden;

            if (_moderationNotificationService is not null && (wasUnderModeration || nowNeedsModeration))
            {
                await _moderationNotificationService.NotifyManagersPostUpdatedByAuthorAsync(
                    post.Id,
                    post.Content,
                    decision.Status,
                    post.ModerationStatus,
                    post.IsHidden,
                    cancellationToken);
            }

            if (decision.Failure is not null)
            {
                await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                    _audit,
                    _moderationNotificationService,
                    "POST",
                    post.Id,
                    post.Content,
                    "UpdatePost",
                    currentUserId,
                    decision.Failure,
                    cancellationToken);
            }

            return Result.Success();
        }
    }
}
