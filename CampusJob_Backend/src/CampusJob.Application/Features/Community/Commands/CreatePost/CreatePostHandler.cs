using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Domain.Entities;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community.Commands.CreatePost
{
    public class CreatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly CreatePostCommandValidator _validator;
        private readonly AnalyzeContentPostHandler _analyzeContentPostHandler;
        private readonly ISystemAudit? _audit;
        public CreatePostHandler(
            IPostRepository postRepository,
            IUnitOfWork unitOfWork,
            CreatePostCommandValidator validator,
            AnalyzeContentPostHandler analyzeContentPostHandler, ISystemAudit? audit = null)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeContentPostHandler = analyzeContentPostHandler;
            _audit = audit;
        }
        public async Task<Result<CreatePostResultDto>> HandleAsync(CreatePostCommand command,string currentUserId, CancellationToken cancellationToken = default)
        {
            AuthenticationRules.RequireUser(currentUserId);
            _validator.Validate(command);
            var decision = await _analyzeContentPostHandler.HandleAsync(command.Type!.Value, command.Content!, cancellationToken);
            var post = new Post
            {
                Content = command.Content!,
                Type = command.Type!.Value,
                UserId = currentUserId
            };

            decision.ApplyTo(post);
            await _postRepository.AddAsync(post, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (_audit is not null && decision.RuleIds.Count > 0)
                await _audit.WriteAsync(AuditLog.Create("COMMUNITY_POST_FLAGGED", "Bài viết khớp quy tắc kiểm duyệt tự động.",
                    new { postId = post.Id, status = PostModerationDecision.StatusCode(post.ModerationStatus), decision.Confidence, decision.RuleIds },
                    level: SystemLogLevel.Warning, metadata: (AuditLog.Current ?? new AuditMetadata()) with { ActorId = currentUserId }), cancellationToken);
            return Result<CreatePostResultDto>.Success(new(post.Id, PostModerationDecision.StatusCode(post.ModerationStatus), PostModerationDecision.Message(post.ModerationStatus)));
        }
    }
}
