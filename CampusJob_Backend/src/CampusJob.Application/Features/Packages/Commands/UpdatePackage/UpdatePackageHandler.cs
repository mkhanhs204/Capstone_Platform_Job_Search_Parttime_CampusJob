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
            throw new ForbiddenException("Chỉ Quản lý (Manager) hoặc Quản trị viên (Admin) mới có quyền cập nhật gói dịch vụ.");
        }

        // 3. Kiểm tra tính hợp lệ của dữ liệu đầu vào
        _validator.Validate(command);

        // 4. Lấy thực thể gói dịch vụ cần cập nhật
        var package = await _packageRepository.GetForUpdateAsync(command.Id, cancellationToken);
        if (package == null)
        {
            return Result<ManagerPackageDto>.Failure("Không tìm thấy gói dịch vụ cần cập nhật.");
        }

        // 5. Kiểm tra tên gói dịch vụ không bị trùng với gói khác
        var name = command.Name.Trim();
        var nameExists = await _packageRepository.ExistsByNameExceptIdAsync(name, command.Id, cancellationToken);
        if (nameExists)
        {
            return Result<ManagerPackageDto>.Failure("Tên gói dịch vụ đã được sử dụng bởi một gói khác.");
        }

        // 6. Cập nhật các trường thông tin
        package.Name = name;
        package.Price = command.Price;
        package.NormalPostLimit = command.NormalPostLimit;
        package.UrgentPostLimit = command.UrgentPostLimit;
        package.DurationDays = command.DurationDays;
        package.IsActive = command.IsActive;

        // 7. Lưu thay đổi vào cơ sở dữ liệu
        await _packageRepository.UpdateAsync(package, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 8. Trả về thông tin gói đã cập nhật
        var dto = new ManagerPackageDto(
            package.Id,
            package.Name,
            package.Price,
            package.NormalPostLimit,
            package.UrgentPostLimit,
            package.DurationDays,
            package.IsActive,
            TotalPurchases: 0);

        return Result<ManagerPackageDto>.Success(dto);
    }
}
