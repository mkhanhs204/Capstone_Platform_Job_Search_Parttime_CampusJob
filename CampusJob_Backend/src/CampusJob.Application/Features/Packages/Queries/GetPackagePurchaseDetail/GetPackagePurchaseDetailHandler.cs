using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;

public class GetPackagePurchaseDetailHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly ICurrentUser _currentUser;

    public GetPackagePurchaseDetailHandler(
        IPackagePurchaseRepository purchaseRepository,
        ICurrentUser currentUser)
    {
        _purchaseRepository = purchaseRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PackagePurchaseDetailDto>> HandleAsync(
        GetPackagePurchaseDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _purchaseRepository.GetByIdAsync(query.PurchaseId, cancellationToken);
        if (purchase is null)
        {
            throw new AppException(ErrorCode.PackagePurchaseNotFound);
        }

        var currentUserId = _currentUser.UserId;
        var role = _currentUser.Role?.Trim().ToUpperInvariant();
        if (role == "RECRUITER" && purchase.RecruiterId != currentUserId)
        {
            throw new AppException(ErrorCode.PaymentOwnershipRequired);
        }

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
