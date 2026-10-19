using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public class ReorderPortfolioMediaHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ReorderPortfolioMediaValidator _validator;

    public ReorderPortfolioMediaHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IUnitOfWork unitOfWork,
        ReorderPortfolioMediaValidator validator)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<IReadOnlyList<PortfolioMediaDto>>> HandleAsync(
        ReorderPortfolioMediaCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new NotFoundException("JobSeeker", userId);

        var currentIds = jobSeeker.JobSeekerPortfolioMedia.Select(media => media.Id).ToHashSet();
        if (currentIds.Count != command.OrderedMediaIds.Count ||
            !currentIds.SetEquals(command.OrderedMediaIds))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.OrderedMediaIds)] =
                    ["Ordered media IDs must contain every current portfolio media ID exactly once."]
            });
        }

        jobSeeker.ReorderPortfolioMedia(command.OrderedMediaIds);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        IReadOnlyList<PortfolioMediaDto> orderedMedia = jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .ThenBy(media => media.Id)
            .Select(media => new PortfolioMediaDto(
                media.Id,
                media.MediaType,
                media.MediaUrl,
                media.Caption,
                media.DisplayOrder))
            .ToList();

        return Result<IReadOnlyList<PortfolioMediaDto>>.Success(orderedMedia);
    }

    private string GetAuthenticatedUserId()
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("An authenticated user is required.");

        return userId;
    }
}
