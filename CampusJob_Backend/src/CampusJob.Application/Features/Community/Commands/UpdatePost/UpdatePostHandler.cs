using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new AppException(ErrorCode.AuthenticationRequired);
            }
            if (string.IsNullOrWhiteSpace(command.Content))
            {
                throw new AppException(ErrorCode.CommunityContentRequired);
            }

          
            var post =  await _postRepository.GetByIdAsync(postId, cancellationToken);
            
            if (post == null)
            {
                throw new AppException(ErrorCode.CommunityPostNotFound);
            }
            if (post.UserId!=currentUserId)
            {
                throw new AppException(ErrorCode.PostForbidden);
            }
            if (command.Content.Length > PostValidationRules.MaxContentLength)
            {
                throw new AppException(ErrorCode.CommunityContentTooLong);
            }

            if (!command.Type.HasValue)
            {
                throw new AppException(ErrorCode.CommunityPostTypeRequired);
            }

            if (!Enum.IsDefined(command.Type.Value))
            {
                throw new AppException(ErrorCode.CommunityPostTypeInvalid);
            }
            post.Content = command.Content;
            post.Type = command.Type.Value;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
