using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;

public class GetTransactionHistoryHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IRecruiterRepository _recruiterRepository;

    public GetTransactionHistoryHandler(
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository)
    {
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
    }

    public async Task<Result<IReadOnlyList<TransactionHistoryItemDto>>> HandleAsync(
        GetTransactionHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var exists = await _recruiterRepository.ExistsAsync(query.RecruiterId, cancellationToken);
        if (!exists)
            return Result<IReadOnlyList<TransactionHistoryItemDto>>.Failure($"Recruiter '{query.RecruiterId}' was not found.");

        var purchases = await _purchaseRepository.GetTransactionHistoryAsync(
            query.RecruiterId,
            query.Status,
            query.FromDateUtc,
            query.ToDateUtc,
            cancellationToken);

        var dtos = purchases.Select(p => new TransactionHistoryItemDto(
            p.Id,
            p.OrderCode,
            p.RecruiterId,
            p.PackageId,
            p.Package?.Name ?? string.Empty,
            p.PricePaid,
            p.Status.ToString().ToUpperInvariant(),
            p.Package?.NormalPostLimit,
            p.Package?.UrgentPostLimit,
            p.Package?.DurationDays,
            p.PurchasedAtUtc
        )).ToList();

        return Result<IReadOnlyList<TransactionHistoryItemDto>>.Success(dtos);
    }
}
