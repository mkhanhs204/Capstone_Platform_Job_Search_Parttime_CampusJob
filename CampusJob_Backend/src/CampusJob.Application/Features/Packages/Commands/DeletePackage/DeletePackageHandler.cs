using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Packages.Commands.DeletePackage;

public class DeletePackageHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IUserAccountRepository _userAccountRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly DeletePackageValidator _validator;

    public DeletePackageHandler(
        IPackageRepository packageRepository,
        IUserAccountRepository userAccountRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        DeletePackageValidator validator)
    {
        _packageRepository = packageRepository;
        _userAccountRepository = userAccountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result> HandleAsync(
        DeletePackageCommand command,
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

        var hasPurchases = await _packageRepository.HasPurchasesAsync(command.Id, cancellationToken);
        if (hasPurchases)
        {
            throw new AppException(ErrorCode.PackageHasPurchasesCannotDelete);
        }

        await _packageRepository.DeleteAsync(package, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
