using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public class ReorderPortfolioMediaHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ReorderPortfolioMediaValidator _validator;
    private readonly ILogger<ReorderPortfolioMediaHandler>? _logger;

    public ReorderPortfolioMediaHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IUnitOfWork unitOfWork,
        ReorderPortfolioMediaValidator validator,
        ILogger<ReorderPortfolioMediaHandler>? logger = null)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<PortfolioMediaDto>>> HandleAsync(
        ReorderPortfolioMediaCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.JobSeekerNotFound);
            var currentIds = jobSeeker.JobSeekerPortfolioMedia.Select(media => media.Id).ToHashSet();
            if (currentIds.Count != command.OrderedMediaIds.Count || !currentIds.SetEquals(command.OrderedMediaIds))
                throw new AppException(ErrorCode.PortfolioReorderSetMismatch);

            jobSeeker.ReorderPortfolioMedia(command.OrderedMediaIds);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            IReadOnlyList<PortfolioMediaDto> orderedMedia = jobSeeker.JobSeekerPortfolioMedia
                .OrderBy(media => media.DisplayOrder).ThenBy(media => media.Id)
                .Select(media => new PortfolioMediaDto(media.Id, media.MediaType, media.MediaUrl, media.Caption, media.DisplayOrder))
                .ToList();
            return Result<IReadOnlyList<PortfolioMediaDto>>.Success(orderedMedia);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await _unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { _logger?.LogWarning(error, "Portfolio reorder rollback could not be confirmed."); }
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
}
