using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Packages.Commands.CreatePackage;

public class CreatePackageHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly CreatePackageValidator _validator;

    public CreatePackageHandler(
        IPackageRepository packageRepository,
        IUserAccountRepository userAccountRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        CreatePackageValidator validator)
    {
        _packageRepository = packageRepository;
        _userAccountRepository = userAccountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<ManagerPackageDto>> HandleAsync(
        CreatePackageCommand command,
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

        var name = command.Name.Trim();
        var exists = await _packageRepository.ExistsByNameAsync(name, cancellationToken);
        if (exists)
        {
            throw new AppException(ErrorCode.PackageNameDuplicate);
        }

        var description = string.IsNullOrWhiteSpace(command.Description)
            ? null
            : command.Description.Trim();

        var package = new Package
        {
            Name = name,
            Price = command.Price,
            NormalPostLimit = command.NormalPostLimit,
            UrgentPostLimit = command.UrgentPostLimit,
            IsActive = command.IsActive,
            Description = description
        };

        await _packageRepository.AddAsync(package, cancellationToken);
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
