using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;

public class GetPaymentStatusHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;

    public GetPaymentStatusHandler(IPackagePurchaseRepository purchaseRepository)
    {
        _purchaseRepository = purchaseRepository;
    }

    public async Task<Result<PaymentStatusDto>> HandleAsync(
        GetPaymentStatusQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByOrderCodeAsync(query.OrderCode, cancellationToken);
        if (purchase is null)
            return Result<PaymentStatusDto>.Failure($"Payment order '{query.OrderCode}' was not found.");

        var dto = new PaymentStatusDto(
            purchase.Id,
            purchase.OrderCode,
            purchase.Status.ToString().ToUpperInvariant(),
            purchase.PricePaid,
            purchase.PurchasedAtUtc,
            purchase.PackageId,
            purchase.Package?.Name ?? string.Empty
        );

        return Result<PaymentStatusDto>.Success(dto);
    }
}
