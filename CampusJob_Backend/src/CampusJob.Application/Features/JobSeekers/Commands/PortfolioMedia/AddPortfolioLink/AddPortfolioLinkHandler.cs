using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public class AddPortfolioLinkHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerPortfolioMediaRepository _portfolioMediaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly AddPortfolioLinkValidator _validator;
    private readonly ILogger<AddPortfolioLinkHandler>? _logger;

    public AddPortfolioLinkHandler(
        ICurrentUser currentUser,
        IJobSeekerPortfolioMediaRepository portfolioMediaRepository,
        IUnitOfWork unitOfWork,
        AddPortfolioLinkValidator validator,
        ILogger<AddPortfolioLinkHandler>? logger = null)
    {
        _currentUser = currentUser;
        _portfolioMediaRepository = portfolioMediaRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result<PortfolioMediaDto>> HandleAsync(
        AddPortfolioLinkCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedUserId();
        _validator.Validate(command);

        await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var jobSeeker = await _portfolioMediaRepository.GetForUpdateAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.JobSeekerNotFound);
            var media = jobSeeker.AddPortfolioMedia(PortfolioMediaType.Link, command.Url.Trim(), command.Caption);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<PortfolioMediaDto>.Success(
                new(media.Id, media.MediaType, media.MediaUrl, media.Caption, media.DisplayOrder));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await _unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { _logger?.LogWarning(error, "Portfolio link rollback could not be confirmed."); }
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
