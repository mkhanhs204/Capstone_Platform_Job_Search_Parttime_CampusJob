using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount
{
    public class CreateUserAccountHandler
    {
        private readonly IUserAccountRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly IPasswordHasher _passwordHasher;
        private readonly CreateUserAccountValidator _validator;

        public CreateUserAccountHandler(
            IUserAccountRepository repository,
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            IPasswordHasher passwordHasher,
            CreateUserAccountValidator validator)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _passwordHasher = passwordHasher;
            _validator = validator;
        }

        public async Task<Result<string>> HandleAsync(CreateUserAccountCommand command, CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập
            var currentUserId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new ForbiddenException();
            }

            // 2. Chỉ Admin đang hoạt động được tạo tài khoản
            var access = await _repository.GetAccessAsync(
                currentUserId,
                cancellationToken
            );

            if (access == null ||
                access.Status != AccountStatus.Active ||
                !string.Equals(
                    access.Role,
                    "ADMIN",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ForbiddenException("Chỉ tài khoản Quản trị viên (Admin) đang hoạt động mới có quyền tạo tài khoản.");
            }

            // 3. Kiểm tra dữ liệu đầu vào
            _validator.Validate(command);

            // 4. Chuẩn hóa thông tin; không Trim mật khẩu
            var username = command.Username.Trim();
            var email = command.Email.Trim();
            var roleName = command.Role.Trim().ToUpperInvariant();

            // 5. Kiểm tra username đã được sử dụng chưa
            var usernameExists = await _repository.ExistsByUsernameAsync(
                username,
                cancellationToken
            );

            if (usernameExists)
            {
                return Result<string>.Failure(
                    "Tên đăng nhập đã được sử dụng."
                );
            }

            // 6. Kiểm tra email đã được sử dụng chưa
            var emailExists = await _repository.ExistsByEmailAsync(
                email,
                cancellationToken
            );

            if (emailExists)
            {
                return Result<string>.Failure(
                    "Email đã được sử dụng."
                );
            }

            // 7. Lấy RoleId từ database
            var role = await _repository.GetRoleByNameAsync(
                roleName,
                cancellationToken
            );

            if (role == null)
            {
                return Result<string>.Failure(
                    "Vai trò chưa được cấu hình trong hệ thống."
                );
            }

            // 8. Tạo tài khoản
            var now = DateTime.UtcNow;

            var user = new User
            {
                Id = Guid.NewGuid().ToString(),

                Username = username,
                Email = email,
                FullName = command.FullName.Trim(),

                PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber)
                    ? null
                    : command.PhoneNumber.Trim(),

                PasswordHash = _passwordHasher.HashPassword(command.Password),

                RoleId = role.Id,

                AccountStatus = AccountStatus.Active,
                EmailVerifiedAtUtc = null,

                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            // 9. Đưa tài khoản vào DbContext
            await _repository.AddAsync(user, cancellationToken);

            // 10. Lưu xuống database
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // 11. Trả về ID của tài khoản vừa tạo
            return Result<string>.Success(user.Id);
        }
    }
}
