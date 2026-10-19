using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Community.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.Queries.GetCommunityPosts
{
    public class GetCommunityPostsHandler
    {
        private readonly IPostRepository _postRepository;
        public GetCommunityPostsHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result<CommunityPostsResponseDto>> HandleAsync(GetCommunityPostsQuery query, CancellationToken cancellationToken = default) {
            if (query.Limit < 1 || query.Limit > 50)
            {
                throw new AppException(ErrorCode.CommunityInvalidLimit);
            }
            var post = await _postRepository.GetCommunityPostsAsync(query.AfterId, query.Limit + 1, cancellationToken);
            var hasMore = post.Count > query.Limit;
            var items = post.Take(query.Limit).ToList();
            var response = new CommunityPostsResponseDto
            {
                Items = items,
                HasMore = hasMore,
                NextAfterId = hasMore ? items.Last().Id : null
            };
            return Result<CommunityPostsResponseDto>.Success(response);
        }
    }
}
