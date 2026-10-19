using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new AppException(ErrorCode.AuthenticationRequired);
            }
            var post = await _postRepository.GetByIdAsync(postId, cancellationToken);

            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.IsHidden)
            {
                throw new AppException(ErrorCode.PostIsHidden);
            }
            var existingLike =  await _postRepository.GetLikeAsync(postId,currentUserId,cancellationToken);
            if (existingLike is not null)
            {
                return Result.Success();
            }
            await _postRepository.EnsureLikeAsync(postId, currentUserId, cancellationToken);
            return Result.Success();
        }
    }
}
