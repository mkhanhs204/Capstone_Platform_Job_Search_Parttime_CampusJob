using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;

public class GetRecruiterQuotaHistoryHandler
{
    private readonly IRecruiterRepository _recruiterRepository;

    public GetRecruiterQuotaHistoryHandler(IRecruiterRepository recruiterRepository)
    {
        _recruiterRepository = recruiterRepository;
    }

    public async Task<Result<IReadOnlyList<RecruiterQuotaLedgerDto>>> HandleAsync(
        GetRecruiterQuotaHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var exists = await _recruiterRepository.ExistsAsync(query.RecruiterId, cancellationToken);
        if (!exists)
            return Result<IReadOnlyList<RecruiterQuotaLedgerDto>>.Failure($"Recruiter '{query.RecruiterId}' was not found.");

        var ledgers = await _recruiterRepository.GetQuotaLedgersByRecruiterIdAsync(query.RecruiterId, cancellationToken);

        var dtos = ledgers.Select(l => new RecruiterQuotaLedgerDto(
            l.Id,
            l.RecruiterId,
            l.PurchaseId,
            l.JobId,
            l.QuotaType.ToString().ToUpperInvariant(),
            l.QuantityChange,
            l.Reason.ToString().ToUpperInvariant(),
            l.CreatedAtUtc
        )).ToList();

        return Result<IReadOnlyList<RecruiterQuotaLedgerDto>>.Success(dtos);
    }
}
