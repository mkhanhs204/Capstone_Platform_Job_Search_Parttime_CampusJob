using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;

public class GetRecruiterPurchasesHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;

    public GetRecruiterPurchasesHandler(IPackagePurchaseRepository purchaseRepository)
    {
        _purchaseRepository = purchaseRepository;
    }

    public async Task<Result<IReadOnlyList<PackagePurchaseDetailDto>>> HandleAsync(
        GetRecruiterPurchasesQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchases = await _purchaseRepository.GetByRecruiterIdAsync(query.RecruiterId, cancellationToken);

        var dtos = purchases.Select(p => new PackagePurchaseDetailDto(
            p.Id,
            p.RecruiterId,
            p.PackageId,
            p.Package?.Name ?? string.Empty,
            p.OrderCode,
            p.Status.ToString().ToUpperInvariant(),
            p.PricePaid,
            p.PurchasedAtUtc,
            p.Package?.NormalPostLimit,
            p.Package?.UrgentPostLimit,
            p.Package?.DurationDays
        )).ToList();

        return Result<IReadOnlyList<PackagePurchaseDetailDto>>.Success(dtos);
    }
}
