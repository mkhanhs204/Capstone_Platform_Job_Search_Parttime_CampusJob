using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Community.Commands.LikePost
{
    public class LikePostHandler
    {
        private readonly IPostRepository _postRepository;

        public LikePostHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result> HandleAsync(long postId, string currentUserId, CancellationToken cancellationToken)
        {
            AuthenticationRules.RequireUser(currentUserId);
            var post = await _postRepository.GetByIdAsync(postId, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.IsHidden)
            {
                throw new AppException(ErrorCode.PostIsHidden);
            }
            await _postRepository.EnsureLikeAsync(postId, currentUserId, cancellationToken);
            return Result.Success();
        }
    }
}
