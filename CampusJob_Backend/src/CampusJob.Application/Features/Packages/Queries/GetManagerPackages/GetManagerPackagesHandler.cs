using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Packages.Queries.GetManagerPackages;

public class GetManagerPackagesHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly ICurrentUser _currentUser;

    public GetManagerPackagesHandler(
        IPackageRepository packageRepository,
        IUserAccountRepository userAccountRepository,
        ICurrentUser currentUser)
    {
        _packageRepository = packageRepository;
        _userAccountRepository = userAccountRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ManagerPackageDto>>> HandleAsync(
        GetManagerPackagesQuery query,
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

        var packages = await _packageRepository.GetAllPackagesAsync(cancellationToken);
        var dtos = packages.Select(p => new ManagerPackageDto(
            p.Id,
            p.Name,
            p.Price,
            p.NormalPostLimit,
            p.UrgentPostLimit,
            p.IsActive,
            TotalPurchases: 0,
            Description: p.Description)).ToList();

        return Result<IReadOnlyList<ManagerPackageDto>>.Success(dtos);
    }
}
