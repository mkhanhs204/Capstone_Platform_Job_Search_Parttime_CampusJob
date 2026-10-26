using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Community.Commands.CreatePost
{
    public class CreatePostHandler
    {
        private readonly IPostRepository _postRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly CreatePostCommandValidator _validator;
        private readonly AnalyzeContentPostHandler _analyzeContentPostHandler;
        public CreatePostHandler(
            IPostRepository postRepository,
            IUnitOfWork unitOfWork,
            CreatePostCommandValidator validator,
            AnalyzeContentPostHandler analyzeContentPostHandler)
        {
            _postRepository = postRepository;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeContentPostHandler = analyzeContentPostHandler;
        }
        public async Task<Result<long>> HandleAsync(CreatePostCommand command,string currentUserId, CancellationToken cancellationToken = default)
        {
            AuthenticationRules.RequireUser(currentUserId);
            _validator.Validate(command);
            await _analyzeContentPostHandler.HandleAsync(command.Type!.Value, command.Content!, cancellationToken);
            var post = new Post
            {
                Content = command.Content!,
                Type = command.Type!.Value,
                UserId = currentUserId
            };

            await _postRepository.AddAsync(post, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<long>.Success(post.Id);
        }
    }
}
