using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Community.DTOs;

namespace CampusJob.Application.Features.Community.Commands.DetailPost
{
    public class DetailPostHandler
    {
        private readonly IPostRepository _postRepository;
        public DetailPostHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result<PostItemDto>> HandleAsync(
            long postId, bool canManage, CancellationToken cancellationToken = default)
        {
            if (postId <= 0)
                throw new AppException(ErrorCode.CommunityPostNotFound);

            var post = await _postRepository.GetPostDetailAsync(postId, canManage, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            return Result<PostItemDto>.Success(post);
        }
    }
}
