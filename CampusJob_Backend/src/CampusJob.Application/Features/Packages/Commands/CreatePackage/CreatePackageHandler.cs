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
            throw new ForbiddenException("Chỉ Quản lý (Manager) hoặc Quản trị viên (Admin) mới có quyền tạo gói dịch vụ.");
        }

        // 3. Kiểm tra tính hợp lệ của dữ liệu đầu vào
        _validator.Validate(command);

        // 4. Kiểm tra tính duy nhất của tên gói dịch vụ
        var name = command.Name.Trim();
        var exists = await _packageRepository.ExistsByNameAsync(name, cancellationToken);
        if (exists)
        {
            return Result<ManagerPackageDto>.Failure("Tên gói dịch vụ đã tồn tại trong hệ thống.");
        }

        // 5. Khởi tạo thực thể gói dịch vụ
        var package = new Package
        {
            Name = name,
            Price = command.Price,
            NormalPostLimit = command.NormalPostLimit,
            UrgentPostLimit = command.UrgentPostLimit,
            DurationDays = command.DurationDays,
            IsActive = command.IsActive
        };

        // 6. Lưu gói dịch vụ vào cơ sở dữ liệu
        await _packageRepository.AddAsync(package, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 7. Trả về kết quả thành công kèm DTO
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
