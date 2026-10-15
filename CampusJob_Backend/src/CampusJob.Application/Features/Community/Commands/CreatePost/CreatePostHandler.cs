using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.Commands.CreatePost
{
    public class CreatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        public CreatePostHandler(IPostRepository postRepository,IUnitOfWork unitOfWork)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
        }
        public async Task<Result<long>> HandleAsync(CreatePostCommand command,string currentUserId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new AppException(ErrorCode.AuthenticationRequired);
            }
            if (string.IsNullOrWhiteSpace(command.Content))
            {
                throw new AppException(ErrorCode.CommunityContentRequired);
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

            var post = new Post
            {
                Content = command.Content,
                Type = command.Type.Value,
                UserId = currentUserId
            };
            await _postRepository.AddAsync(post, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<long>.Success(post.Id);
        }
    }
}
