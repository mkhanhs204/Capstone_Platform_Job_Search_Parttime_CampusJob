using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;

public class DeletePortfolioMediaHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly DeletePortfolioMediaValidator _validator;
    private readonly ILogger<DeletePortfolioMediaHandler> _logger;

    public DeletePortfolioMediaHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        DeletePortfolioMediaValidator validator,
        ILogger<DeletePortfolioMediaHandler> logger)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result> HandleAsync(
        DeletePortfolioMediaCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new NotFoundException("JobSeeker", userId);

        var media = jobSeeker.JobSeekerPortfolioMedia.SingleOrDefault(item => item.Id == command.MediaId);
        if (media == null)
            throw new NotFoundException("JobSeekerPortfolioMedia", command.MediaId);

        var removedMedia = jobSeeker.RemovePortfolioMedia(command.MediaId)
            ?? throw new NotFoundException("JobSeekerPortfolioMedia", command.MediaId);
        _portfolioMediaRepository.Remove(removedMedia);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (removedMedia.MediaType is PortfolioMediaType.Image or PortfolioMediaType.Video)
            await TryDeleteStoredFileAsync(removedMedia.MediaUrl);

        return Result.Success();
    }

    private async Task TryDeleteStoredFileAsync(string mediaUrl)
    {
        try
        {
            await _fileStorage.DeleteFileAsync(mediaUrl, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Portfolio media {MediaUrl} was removed from the database but storage cleanup failed.",
                mediaUrl);
        }
    }

    private string GetAuthenticatedUserId()
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("An authenticated user is required.");

        return userId;
    }
}
