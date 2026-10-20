using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.Queries.GetPostComments
{
    public class GetPostCommentsHandler
    {
        private readonly IPostRepository _postRepository;
        public GetPostCommentsHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result<PostCommentsResponseDto>> HandleAsync(long postId, GetPostCommentsQuery query,CancellationToken cancellation = default)
        {
            if (query.Limit < 1 || query.Limit > 50)
            {
                throw new AppException(ErrorCode.CommunityInvalidLimit);
            }
            var post = await _postRepository.GetByIdAsync(postId,cancellation);
            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.IsHidden)
            {
                throw new AppException(ErrorCode.PostIsHidden);
            }
            var comments = await _postRepository.GetPostCommentsAsync(postId,query.AfterId,query.Limit+1, cancellation);
            var hasMore = comments.Count > query.Limit;
            var items = comments.Take(query.Limit).ToList();
            var response = new PostCommentsResponseDto
            {
                Items = items,
                HasMore = hasMore,
                NextAfterId = hasMore ? items.Last().Id : null
            };
            return Result<PostCommentsResponseDto>.Success(response);
        }
    }
}
