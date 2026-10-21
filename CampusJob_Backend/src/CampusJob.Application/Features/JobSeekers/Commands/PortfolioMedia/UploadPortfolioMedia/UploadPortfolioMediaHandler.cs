using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;

public class UploadPortfolioMediaHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UploadPortfolioMediaValidator _validator;
    private readonly ILogger<UploadPortfolioMediaHandler> _logger;

    public UploadPortfolioMediaHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        UploadPortfolioMediaValidator validator,
        ILogger<UploadPortfolioMediaHandler> logger)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result<PortfolioMediaDto>> HandleAsync(
        UploadPortfolioMediaCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new NotFoundException("JobSeeker", userId);

        var storageFileName = BuildStorageFileName(userId, command.FileName);
        var uploadedMediaUrl = await _fileStorage.UploadFileAsync(
            command.FileStream,
            storageFileName,
            command.ContentType.Trim(),
            cancellationToken);
        var mediaUrl = uploadedMediaUrl.Trim();

        try
        {
            if (string.IsNullOrWhiteSpace(mediaUrl) ||
                mediaUrl.Length > JobSeekerPortfolioMedia.MediaUrlMaxLength)
            {
                throw new ValidationException(new Dictionary<string, string[]>
                {
                    [nameof(mediaUrl)] =
                        [$"Uploaded media URL cannot exceed {JobSeekerPortfolioMedia.MediaUrlMaxLength} characters."]
                });
            }

            var media = jobSeeker.AddPortfolioMedia(
                command.MediaType,
                mediaUrl,
                command.Caption);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<PortfolioMediaDto>.Success(ToDto(media));
        }
        catch
        {
            await TryDeleteUploadedFileAsync(mediaUrl);
            throw;
        }
    }

    private string GetAuthenticatedUserId()
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("An authenticated user is required.");

        return userId;
    }

    private static string BuildStorageFileName(string userId, string originalFileName)
    {
        var extension = Path.GetExtension(Path.GetFileName(originalFileName));
        var safeExtension = extension.Length > 1 && extension[1..].All(char.IsLetterOrDigit)
            ? extension.ToLowerInvariant()
            : string.Empty;

        return $"portfolio/{userId}/{Guid.NewGuid():N}{safeExtension}";
    }

    private async Task TryDeleteUploadedFileAsync(string mediaUrl)
    {
        try
        {
            await _fileStorage.DeleteFileAsync(mediaUrl, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Could not remove uploaded portfolio media {MediaUrl} after persistence failed.",
                mediaUrl);
        }
    }

    private static PortfolioMediaDto ToDto(JobSeekerPortfolioMedia media) =>
        new(media.Id, media.MediaType, media.MediaUrl, media.Caption, media.DisplayOrder);
}
