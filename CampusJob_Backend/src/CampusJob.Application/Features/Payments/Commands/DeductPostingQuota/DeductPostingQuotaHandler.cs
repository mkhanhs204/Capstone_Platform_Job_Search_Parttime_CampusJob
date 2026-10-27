using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;

public class DeductPostingQuotaHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly DeductPostingQuotaValidator _validator;

    public DeductPostingQuotaHandler(
        IRecruiterRepository recruiterRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        DeductPostingQuotaValidator validator)
    {
        _recruiterRepository = recruiterRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<bool>> HandleAsync(
        DeductPostingQuotaCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        _validator.Validate(command);

        var exists = await _recruiterRepository.ExistsAsync(currentUserId, cancellationToken);
        if (!exists)
        {
            throw new AppException(ErrorCode.RecruiterNotFound);
        }

        var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(currentUserId, cancellationToken);

        if (command.IsUrgent)
        {
            if (quota is null || quota.UrgentPostsRemaining < 1)
            {
                throw new AppException(ErrorCode.InsufficientPostingQuota);
            }

            quota.UrgentPostsRemaining -= 1;
            await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);

            await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
            {
                RecruiterId = currentUserId,
                JobId = command.JobId,
                QuotaType = RecruiterQuotaLedgerQuotaType.Urgent,
                QuantityChange = -1,
                Reason = RecruiterQuotaLedgerReason.JobPosted,
                CreatedAtUtc = DateTime.UtcNow
            }, cancellationToken);
        }
        else
        {
            if (quota is null || quota.NormalPostsRemaining < 1)
            {
                throw new AppException(ErrorCode.InsufficientPostingQuota);
            }

            quota.NormalPostsRemaining -= 1;
            await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);

            await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
            {
                RecruiterId = currentUserId,
                JobId = command.JobId,
                QuotaType = RecruiterQuotaLedgerQuotaType.Normal,
                QuantityChange = -1,
                Reason = RecruiterQuotaLedgerReason.JobPosted,
                CreatedAtUtc = DateTime.UtcNow
            }, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
