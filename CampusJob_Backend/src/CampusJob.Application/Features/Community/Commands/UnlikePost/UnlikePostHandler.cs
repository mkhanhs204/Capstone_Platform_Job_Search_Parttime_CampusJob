using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.Commands.UnlikePost
{
    public class UnlikePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        public UnlikePostHandler(IPostRepository postRepository, IUnitOfWork unitOfWork)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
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
           
            var existingLike =  await _postRepository.GetLikeAsync(postId, currentUserId, cancellationToken);
            if (existingLike is null)
            {
                return Result.Success();
            }
            _postRepository.RemoveLike(existingLike);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
    }
}
