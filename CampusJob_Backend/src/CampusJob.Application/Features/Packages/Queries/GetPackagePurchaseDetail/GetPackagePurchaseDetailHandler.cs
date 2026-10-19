using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;

public class GetPackagePurchaseDetailHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;

    public GetPackagePurchaseDetailHandler(IPackagePurchaseRepository purchaseRepository)
    {
        _purchaseRepository = purchaseRepository;
    }

    public async Task<Result<PackagePurchaseDetailDto>> HandleAsync(
        GetPackagePurchaseDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByIdAsync(query.PurchaseId, cancellationToken);
        if (purchase is null)
            return Result<PackagePurchaseDetailDto>.Failure($"Package purchase with ID {query.PurchaseId} was not found.");

        var dto = new PackagePurchaseDetailDto(
            purchase.Id,
            purchase.RecruiterId,
            purchase.PackageId,
            purchase.Package?.Name ?? string.Empty,
            purchase.OrderCode,
            purchase.Status.ToString().ToUpperInvariant(),
            purchase.PricePaid,
            purchase.PurchasedAtUtc,
            purchase.Package?.NormalPostLimit,
            purchase.Package?.UrgentPostLimit,
            purchase.Package?.DurationDays
        );

        return Result<PackagePurchaseDetailDto>.Success(dto);
    }
}
