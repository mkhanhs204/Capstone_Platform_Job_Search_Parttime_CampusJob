using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;

namespace CampusJob.Application.Features.Community.Commands.UpdatePost
{
    public class UpdatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly UpdatePostCommandValidator _validator;
        private readonly AnalyzeContentPostHandler _analyzeContentPostHandler;
        public UpdatePostHandler(
            IPostRepository postRepository,
            IUnitOfWork unitOfWork,
            UpdatePostCommandValidator validator,
            AnalyzeContentPostHandler analyzeContentPostHandler)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeContentPostHandler = analyzeContentPostHandler;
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
            var decision = await _analyzeContentPostHandler.HandleAsync(command.Type!.Value,command.Content!,cancellationToken);
            decision.ApplyTo(post);
            post.Content = command.Content!;
            post.Type = command.Type!.Value;
            post.CreatedAtUtc = DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
