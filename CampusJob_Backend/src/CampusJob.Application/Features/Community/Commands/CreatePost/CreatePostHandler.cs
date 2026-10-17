using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;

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
            PostRules.RequireUser(currentUserId);
            var content = PostRules.ValidateContent(command.Content);

            var type = PostRules.ValidateType(command.Type);

            var post = new Post
            {
                Content = content,
                Type = type,
                UserId = currentUserId
            };
            await _postRepository.AddAsync(post, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<long>.Success(post.Id);
        }
    }
}
