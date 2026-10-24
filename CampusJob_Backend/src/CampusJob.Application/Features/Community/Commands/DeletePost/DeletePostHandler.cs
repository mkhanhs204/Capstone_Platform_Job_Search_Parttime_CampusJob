using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Community.Commands.DeletePost
{
    public class DeletePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        public DeletePostHandler(IPostRepository postRepository, IUnitOfWork unitOfWork)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
        }
        public async Task<Result> HandleAsync(long postId, string currentUserId,CancellationToken cancellation = default)
        {
            AuthenticationRules.RequireUser(currentUserId);
            var post = await _postRepository.GetByIdAsync(postId, cancellation);
            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.UserId != currentUserId)
            {
                throw new AppException(ErrorCode.PostForbidden);
            }
             _postRepository.DeletePost(post);
            await _unitOfWork.SaveChangesAsync(cancellation);
            return Result.Success();
        }
    }
}
