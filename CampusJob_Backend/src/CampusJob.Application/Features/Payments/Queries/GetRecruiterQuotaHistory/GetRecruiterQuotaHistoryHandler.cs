using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;

public class GetRecruiterQuotaHistoryHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ICurrentUser _currentUser;

    public GetRecruiterQuotaHistoryHandler(
        IRecruiterRepository recruiterRepository,
        ICurrentUser currentUser)
    {
        _recruiterRepository = recruiterRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<RecruiterQuotaLedgerDto>>> HandleAsync(
        GetRecruiterQuotaHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        var exists = await _recruiterRepository.ExistsAsync(currentUserId, cancellationToken);
        if (!exists)
        {
            throw new AppException(ErrorCode.RecruiterNotFound);
        }

        var ledgers = await _recruiterRepository.GetQuotaLedgersByRecruiterIdAsync(
            currentUserId,
            query.PageNumber,
            query.PageSize,
            cancellationToken);

        var dtos = ledgers.Items.Select(l => new RecruiterQuotaLedgerDto(
            l.Id,
            l.RecruiterId,
            l.PurchaseId,
            l.JobId,
            l.QuotaType.ToString().ToUpperInvariant(),
            l.QuantityChange,
            l.Reason.ToString().ToUpperInvariant(),
            l.CreatedAtUtc
        )).ToList();

        var paginatedResult = new PaginatedResult<RecruiterQuotaLedgerDto>(
            dtos,
            ledgers.TotalCount,
            ledgers.PageNumber,
            ledgers.PageSize);

        return Result<PaginatedResult<RecruiterQuotaLedgerDto>>.Success(paginatedResult);
    }
}
