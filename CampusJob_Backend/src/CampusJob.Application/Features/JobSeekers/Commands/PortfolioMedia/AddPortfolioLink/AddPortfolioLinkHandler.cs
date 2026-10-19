using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public class AddPortfolioLinkHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly AddPortfolioLinkValidator _validator;

    public AddPortfolioLinkHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IUnitOfWork unitOfWork,
        AddPortfolioLinkValidator validator)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<PortfolioMediaDto>> HandleAsync(
        AddPortfolioLinkCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new NotFoundException("JobSeeker", userId);

        var media = jobSeeker.AddPortfolioMedia(
            PortfolioMediaType.Link,
            command.Url.Trim(),
            command.Caption);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<PortfolioMediaDto>.Success(
            new PortfolioMediaDto(
                media.Id,
                media.MediaType,
                media.MediaUrl,
                media.Caption,
                media.DisplayOrder));
    }

    private string GetAuthenticatedUserId()
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("An authenticated user is required.");

        return userId;
    }
}
