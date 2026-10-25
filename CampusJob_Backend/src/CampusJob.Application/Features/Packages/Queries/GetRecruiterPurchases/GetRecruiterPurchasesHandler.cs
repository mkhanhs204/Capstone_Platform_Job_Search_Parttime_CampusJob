using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;

namespace CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;

public class GetRecruiterPurchasesHandler
{
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly ICurrentUser _currentUser;

    public GetRecruiterPurchasesHandler(
        IPackagePurchaseRepository purchaseRepository,
        ICurrentUser currentUser)
    {
        _purchaseRepository = purchaseRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<PackagePurchaseDetailDto>>> HandleAsync(
        GetRecruiterPurchasesQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        var purchases = await _purchaseRepository.GetByRecruiterIdAsync(
            currentUserId,
            query.PageNumber,
            query.PageSize,
            cancellationToken);

        var dtos = purchases.Items.Select(p => new PackagePurchaseDetailDto(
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

        var paginatedResult = new PaginatedResult<PackagePurchaseDetailDto>(
            dtos,
            purchases.TotalCount,
            purchases.PageNumber,
            purchases.PageSize);

        return Result<PaginatedResult<PackagePurchaseDetailDto>>.Success(paginatedResult);
    }
}
