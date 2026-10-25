using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Validation;
using CampusJob.Application.Features.Community.DTOs;

namespace CampusJob.Application.Features.Community.Queries.GetCommunityPosts
{
    public class GetCommunityPostsHandler
    {
        private readonly IPostRepository _postRepository;
        public GetCommunityPostsHandler(IPostRepository postRepository)
        {
            _postRepository = postRepository;
        }
        public async Task<Result<CommunityPostsResponseDto>> HandleAsync(GetCommunityPostsQuery query,
            bool canManage = false, CancellationToken cancellationToken = default) {
            if (query.Limit < 1 || query.Limit > 50)
            {
                throw new AppException(ErrorCode.CommunityInvalidLimit);
            }
            if (query.AfterId is <= 0)
                throw new AppException(ErrorCode.CommunityPaginationInvalid);
            if (query.Type.HasValue && !Enum.IsDefined(query.Type.Value))
                throw new AppException(ErrorCode.CommunityPostTypeInvalid);
            ListFilterRules.Validate(query, ErrorCode.CommunityFilterInvalid);
            if (ListFilterRules.InvalidId(query.AuthorId))
                throw new AppException(ErrorCode.CommunityFilterInvalid);
            if (query.IsHidden == true && !canManage)
                throw new AppException(ErrorCode.CommunityHiddenPostsForbidden);

            var post = await _postRepository.GetCommunityPostsAsync(
                query.AfterId, query.Limit + 1, query, canManage, cancellationToken);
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
