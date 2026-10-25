using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;

public class GetPaymentStatusHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly ICurrentUser _currentUser;

    public GetPaymentStatusHandler(
        IPackagePurchaseRepository purchaseRepository,
        ICurrentUser currentUser)
    {
        _purchaseRepository = purchaseRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaymentStatusDto>> HandleAsync(
        GetPaymentStatusQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByOrderCodeAsync(query.OrderCode, cancellationToken);
        if (purchase is null)
        {
            throw new AppException(ErrorCode.PaymentOrderNotFound);
        }

        var currentUserId = _currentUser.UserId;
        var role = _currentUser.Role?.Trim().ToUpperInvariant();
        if (role == "RECRUITER" && purchase.RecruiterId != currentUserId)
        {
            throw new AppException(ErrorCode.PaymentOwnershipRequired);
        }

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
