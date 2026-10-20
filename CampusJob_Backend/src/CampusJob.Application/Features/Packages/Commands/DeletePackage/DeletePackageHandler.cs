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
        // 1. Kiểm tra xác thực người dùng
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new ForbiddenException("Yêu cầu đăng nhập để thực hiện chức năng này.");
        }

        // 2. Kiểm tra vai trò & trạng thái tài khoản
        var access = await _userAccountRepository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new ForbiddenException("Tài khoản chưa được kích hoạt hoặc không tồn tại.");
        }

        var role = access.Role.Trim().ToUpperInvariant();
        if (role != "MANAGER" && role != "ADMIN")
        {
            throw new ForbiddenException("Chỉ Quản lý (Manager) hoặc Quản trị viên (Admin) mới có quyền xóa gói dịch vụ.");
        }

        // 3. Kiểm tra tính hợp lệ của dữ liệu đầu vào
        _validator.Validate(command);

        // 4. Lấy thực thể gói dịch vụ cần xóa
        var package = await _packageRepository.GetForUpdateAsync(command.Id, cancellationToken);
        if (package == null)
        {
            return Result.Failure("Không tìm thấy gói dịch vụ cần xóa.");
        }

        // 5. Kiểm tra lịch sử giao dịch: tuyệt đối không xóa gói đã từng được mua (SRS Section 14.4)
        var hasPurchases = await _packageRepository.HasPurchasesAsync(command.Id, cancellationToken);
        if (hasPurchases)
        {
            return Result.Failure("Không thể xóa gói dịch vụ đã phát sinh giao dịch mua trong lịch sử. Vui lòng sử dụng tính năng Ẩn gói dịch vụ.");
        }

        // 6. Xóa gói dịch vụ khỏi cơ sở dữ liệu
        await _packageRepository.DeleteAsync(package, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
