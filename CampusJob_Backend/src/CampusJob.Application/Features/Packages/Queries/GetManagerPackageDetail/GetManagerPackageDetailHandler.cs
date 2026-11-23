using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Packages.Queries.GetManagerPackageDetail;

public class GetManagerPackageDetailHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;

    public GetManagerPackageDetailHandler(
        IPackageRepository packageRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser)
    {
        _packageRepository = packageRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<ManagerPackageDto>> HandleAsync(
        GetManagerPackageDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        var access = await _userAccountRepository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        }

        var role = access.Role.Trim().ToUpperInvariant();
        if (role != "MANAGER" && role != "ADMIN")
        {
            throw new AppException(ErrorCode.ManagerAccessRequired);
        }

        var package = await _packageRepository.GetByIdIncludeInactiveAsync(query.Id, cancellationToken);
        if (package is null)
        {
            throw new AppException(ErrorCode.PackageNotFound);
        }

        var dto = new ManagerPackageDto(
            package.Id,
            package.Name,
            package.Price,
            package.NormalPostLimit,
            package.UrgentPostLimit,
            package.IsActive,
            TotalPurchases: 0,
            Description: package.Description);

        return Result<ManagerPackageDto>.Success(dto);
    }
}
