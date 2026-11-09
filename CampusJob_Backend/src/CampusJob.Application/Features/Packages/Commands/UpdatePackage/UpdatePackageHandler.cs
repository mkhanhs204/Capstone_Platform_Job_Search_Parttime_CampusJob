using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Packages.Commands.UpdatePackage;

public class UpdatePackageHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly UpdatePackageValidator _validator;

    public UpdatePackageHandler(
        IPackageRepository packageRepository,
        IUserAccountRepository userAccountRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        UpdatePackageValidator validator)
    {
        _packageRepository = packageRepository;
        _userAccountRepository = userAccountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<ManagerPackageDto>> HandleAsync(
        UpdatePackageCommand command,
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

        _validator.Validate(command);

        var package = await _packageRepository.GetForUpdateAsync(command.Id, cancellationToken);
        if (package == null)
        {
            throw new AppException(ErrorCode.PackageNotFound);
        }

        var name = command.Name.Trim();
        var nameExists = await _packageRepository.ExistsByNameExceptIdAsync(name, command.Id, cancellationToken);
        if (nameExists)
        {
            throw new AppException(ErrorCode.PackageNameDuplicate);
        }

        package.Name = name;
        package.Price = command.Price;
        package.NormalPostLimit = command.NormalPostLimit;
        package.UrgentPostLimit = command.UrgentPostLimit;
        package.IsActive = command.IsActive;
        package.Description = string.IsNullOrWhiteSpace(command.Description)
            ? null
            : command.Description.Trim();

        await _packageRepository.UpdateAsync(package, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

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
