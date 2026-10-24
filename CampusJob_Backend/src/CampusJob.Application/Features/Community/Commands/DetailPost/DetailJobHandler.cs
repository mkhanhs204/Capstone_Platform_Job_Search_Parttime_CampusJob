using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Community.DTOs;

namespace CampusJob.Application.Features.Community.Commands.DetailPost
{
    public class DetailJobHandler
    {
        private readonly IPostRepository _postRepository;
        public DetailJobHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result<PostItemDto>> HandleAsync(long postId,CancellationToken cancellationToken)
        {
            var post = await _postRepository.GetByIdAsync(postId, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            var response = new PostItemDto
            {
                Id = post.Id,
                Content = post.Content,
                Type = post.Type,
                CreatedAtUtc = post.CreatedAtUtc,
                AuthorName = post.User.FullName,
                LikeCount = post.PostLikes.Count,
                CommentCount = post.PostComments.Count,
            };
            return Result<PostItemDto>.Success(response);
        }
    }
}
