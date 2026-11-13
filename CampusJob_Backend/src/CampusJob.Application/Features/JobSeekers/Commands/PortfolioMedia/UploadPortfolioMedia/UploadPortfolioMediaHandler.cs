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

        if (!await _portfolioMediaRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Upload before opening the transaction; never hold the owner lock during network I/O.
        var storageFileName = BuildStorageFileName(userId, command.FileName);
        var uploadedMediaUrl = await _fileStorage.UploadFileAsync(
            command.FileStream,
            storageFileName,
            command.ContentType.Trim(),
            cancellationToken);
        var mediaUrl = uploadedMediaUrl?.Trim() ?? string.Empty;
        var transactionStarted = false;
        var commitAttempted = false;

        try
        {
            if (string.IsNullOrWhiteSpace(mediaUrl) ||
                mediaUrl.Length > JobSeekerPortfolioMedia.MediaUrlMaxLength)
            {
                throw new AppException(ErrorCode.PortfolioUrlTooLong);
            }

            await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
            transactionStarted = true;
            var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.JobSeekerNotFound);
            var media = jobSeeker.AddPortfolioMedia(
                command.MediaType,
                mediaUrl,
                command.Caption);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            commitAttempted = true;
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<PortfolioMediaDto>.Success(ToDto(media));
        }
        catch
        {
            var rolledBack = !transactionStarted;
            if (transactionStarted)
            {
                using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(recovery.Token);
                    rolledBack = true;
                }
                catch (Exception error) { _logger.LogWarning(error, "Portfolio upload rollback could not be confirmed."); }
            }
            // A failed commit response may still mean the row was committed. Keep its file until
            // reconciliation rather than deleting an asset that a persisted portfolio may reference.
            if (!commitAttempted && rolledBack) await TryDeleteUploadedFileAsync(mediaUrl);
            else _logger.LogWarning("Portfolio upload persistence outcome is uncertain; retaining the uploaded media.");
            throw;
        }
    }

    private string GetAuthenticatedUserId()
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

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
