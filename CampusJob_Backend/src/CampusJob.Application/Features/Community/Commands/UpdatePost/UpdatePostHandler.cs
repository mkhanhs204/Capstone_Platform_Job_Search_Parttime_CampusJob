using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Community.Commands.UpdatePost
{
    public class UpdatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        public UpdatePostHandler(IPostRepository postRepository, IUnitOfWork unitOfWork)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
        }
        public async Task<Result> HandleAsync(long postId,UpdatePostCommad command, string currentUserId,CancellationToken cancellationToken = default)
        {
            PostRules.RequireUser(currentUserId);
            var content = PostRules.ValidateContent(command.Content);

            var post =  await _postRepository.GetByIdAsync(postId, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.UserId!=currentUserId)
            {
                throw new AppException(ErrorCode.PostForbidden);
            }
            var type = PostRules.ValidateType(command.Type);
            post.Content = content;
            post.Type = type;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
