using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;

public class GetTransactionHistoryHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ICurrentUser _currentUser;

    public GetTransactionHistoryHandler(
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository,
        ICurrentUser currentUser)
    {
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<TransactionHistoryItemDto>>> HandleAsync(
        GetTransactionHistoryQuery query,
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

        var purchases = await _purchaseRepository.GetTransactionHistoryAsync(
            currentUserId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            query.PageNumber,
            query.PageSize,
            cancellationToken);

        var dtos = purchases.Items.Select(p => new TransactionHistoryItemDto(
            p.Id,
            p.OrderCode,
            p.RecruiterId,
            p.PackageId,
            p.Package?.Name ?? string.Empty,
            p.PricePaid,
            p.Status.ToString().ToUpperInvariant(),
            p.Package?.NormalPostLimit,
            p.Package?.UrgentPostLimit,
            DateTime.SpecifyKind(p.PurchasedAtUtc, DateTimeKind.Utc)
        )).ToList();

        var paginatedResult = new PaginatedResult<TransactionHistoryItemDto>(
            dtos,
            purchases.TotalCount,
            purchases.PageNumber,
            purchases.PageSize);

        return Result<PaginatedResult<TransactionHistoryItemDto>>.Success(paginatedResult);
    }
}
