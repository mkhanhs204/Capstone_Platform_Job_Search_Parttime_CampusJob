using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;

public class DeleteCvHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerCvRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<DeleteCvHandler> _logger;

    public DeleteCvHandler(ICurrentUser currentUser, IJobSeekerCvRepository repository,
        IUnitOfWork unitOfWork, ILogger<DeleteCvHandler> logger)
    {
        _currentUser = currentUser;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> HandleAsync(DeleteCvCommand command, CancellationToken cancellationToken = default)
    {
        var ownerId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(ownerId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        cancellationToken.ThrowIfCancellationRequested();

        var commitAttempted = false;
        try
        {
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            // Decide under the same row lock as Upload CV; never reuse a read made before the transaction.
            var profile = await _repository.GetForUpdateAsync(ownerId, cancellationToken)
                ?? throw new AppException(ErrorCode.JobSeekerNotFound);
            var cv = profile.RemoveCurrentCv()
                ?? throw new AppException(ErrorCode.CvNotFound);
            _repository.Remove(cv);

            // Only the jobseeker_cv row is removed. The stored document is retained because historical
            // Application.CvSnapshotUrl values may still reference it (BR-34).
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            // Existing UoW also flushes on commit (a no-op here). Keep its shared contract unchanged.
            commitAttempted = true;
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result.Success();
        }
        catch
        {
            // The request token may already be cancelled; rollback uses an independent bounded token.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await _unitOfWork.RollbackTransactionAsync(recovery.Token);
            }
            catch
            {
                _logger.LogWarning("CV deletion rollback could not be confirmed.");
            }
            if (commitAttempted)
                _logger.LogWarning("CV deletion commit outcome is uncertain; current CV state must be re-read.");
            throw;
        }
    }
}
