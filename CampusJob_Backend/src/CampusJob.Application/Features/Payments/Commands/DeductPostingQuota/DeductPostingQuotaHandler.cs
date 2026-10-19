using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;

public class DeductPostingQuotaHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DeductPostingQuotaHandler(
        IRecruiterRepository recruiterRepository,
        IUnitOfWork unitOfWork)
    {
        _recruiterRepository = recruiterRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> HandleAsync(
        DeductPostingQuotaCommand command,
        CancellationToken cancellationToken = default)
    {
        var exists = await _recruiterRepository.ExistsAsync(command.RecruiterId, cancellationToken);
        if (!exists)
            return Result<bool>.Failure($"Recruiter '{command.RecruiterId}' was not found.");

        var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(command.RecruiterId, cancellationToken);

        if (command.IsUrgent)
        {
            if (quota is null || quota.UrgentPostsRemaining < 1)
            {
                // BR-02
                return Result<bool>.Failure("Recruiter does not have enough URGENT posting quota. Please purchase a posting package.");
            }

            quota.UrgentPostsRemaining -= 1;
            await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);

            // BR-03
            await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
            {
                RecruiterId = command.RecruiterId,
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
                // BR-02
                return Result<bool>.Failure("Recruiter does not have enough NORMAL posting quota. Please purchase a posting package.");
            }

            quota.NormalPostsRemaining -= 1;
            await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);

            // BR-03
            await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
            {
                RecruiterId = command.RecruiterId,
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
