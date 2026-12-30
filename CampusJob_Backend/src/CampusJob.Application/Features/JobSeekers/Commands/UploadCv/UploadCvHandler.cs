using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.UploadCv;

public class UploadCvHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerCvRepository _repository;
    private readonly IProtectedDocumentStorage _storage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly UploadCvValidator _validator;
    private readonly ILogger<UploadCvHandler> _logger;

    public UploadCvHandler(ICurrentUser currentUser, IJobSeekerCvRepository repository,
        IProtectedDocumentStorage storage, IUnitOfWork unitOfWork, IClock clock,
        UploadCvValidator validator, ILogger<UploadCvHandler> logger)
    {
        _currentUser = currentUser;
        _repository = repository;
        _storage = storage;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result<UploadCvResult>> HandleAsync(UploadCvCommand command, CancellationToken cancellationToken = default)
    {
        var ownerId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(ownerId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        cancellationToken.ThrowIfCancellationRequested();
        var name = _validator.Validate(command);
        if (await _repository.GetForReadAsync(ownerId, cancellationToken) is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);
        await using var content = await _validator.ReadValidatedContentAsync(command, cancellationToken);

        // Network upload must not hold a database row lock.
        var reference = await _storage.UploadPdfAsync(content, ownerId, cancellationToken);
        var commitAttempted = false;
        try
        {
            // Under REPEATABLE READ, locking a CV row that does not exist yet locks the index gap instead, so
            // first uploads by different owners deadlock on INSERT. READ COMMITTED takes no such gap lock;
            // the owner row lock still serializes uploads by the same person.
            await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
            var profile = await _repository.GetForUpdateAsync(ownerId, cancellationToken);
            if (profile is null) throw new AppException(ErrorCode.JobSeekerNotFound);
            var created = profile.JobSeekerCv is null;
            var cv = profile.SetCurrentCv(reference, name, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            // Existing UoW also flushes on commit (a no-op here). Keep its shared contract unchanged.
            // Once commit is attempted its outcome can be ambiguous: retain the new resource on failure.
            commitAttempted = true;
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<UploadCvResult>.Success(new(new(cv.Id, cv.OriginalFileName, cv.UploadedAtUtc), created));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var rolledBack = false;
            try
            {
                await _unitOfWork.RollbackTransactionAsync(recovery.Token);
                rolledBack = true;
            }
            catch
            {
                _logger.LogWarning("CV transaction rollback could not be confirmed; retaining the new protected document.");
            }
            if (!commitAttempted && rolledBack)
            {
                try { await _storage.DeleteUncommittedAsync(reference, ownerId, recovery.Token); }
                catch { _logger.LogWarning("Could not remove an uncommitted CV document; retention cleanup is required."); }
            }
            else
                _logger.LogWarning("CV persistence outcome is uncertain; retaining the new protected document for reconciliation.");
            throw;
        }
    }
}
