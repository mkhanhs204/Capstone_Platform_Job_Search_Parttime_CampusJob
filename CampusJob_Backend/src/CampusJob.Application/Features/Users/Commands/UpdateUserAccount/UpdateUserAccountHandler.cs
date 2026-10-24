using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount
{
    public class UpdateUserAccountHandler
    {
        private readonly IUserAccountRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly UpdateUserAccountValidator _validator;

        public UpdateUserAccountHandler(
            IUserAccountRepository repository,
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            UpdateUserAccountValidator validator)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _validator = validator;
        }

        public async Task<Result> HandleAsync(
            UpdateUserAccountCommand command,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập
            var currentUserId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new ForbiddenException();
            }

            // 2. Chỉ Admin đang hoạt động được sửa tài khoản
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
                throw new ForbiddenException("Chỉ tài khoản Quản trị viên (Admin) đang hoạt động mới có quyền cập nhật tài khoản.");
            }

            // 3. Kiểm tra dữ liệu đầu vào
            _validator.Validate(command);

            // 4. Lấy tài khoản thuộc phạm vi được phép sửa
            var allowedRoles = new[]
            {
            "JOBSEEKER",
            "RECRUITER",
            "MANAGER"
        };

            var user = await _repository.GetForUpdateAsync(
                command.UserId,
                allowedRoles,
                cancellationToken
            );

            if (user == null)
            {
                throw new NotFoundException(
                    "Không tìm thấy tài khoản trong phạm vi được phép cập nhật."
                );
            }

            // 5. Chuẩn hóa thông tin
            var username = command.Username.Trim();
            var email = command.Email.Trim();

            // 6. Kiểm tra username có thuộc tài khoản khác không
            var usernameExists =
                await _repository.ExistsByUsernameExceptUserAsync(
                    username,
                    user.Id,
                    cancellationToken
                );

            if (usernameExists)
            {
                return Result.Failure(
                    "Tên đăng nhập đã được tài khoản khác sử dụng."
                );
            }

            // 7. Kiểm tra email có thuộc tài khoản khác không
            var emailExists =
                await _repository.ExistsByEmailExceptUserAsync(
                    email,
                    user.Id,
                    cancellationToken
                );

            if (emailExists)
            {
                return Result.Failure(
                    "Email đã được tài khoản khác sử dụng."
                );
            }

            // 8. Nếu email thay đổi, xóa thông tin xác minh email cũ
            if (!string.Equals(user.Email, email, StringComparison.Ordinal))
            {
                user.EmailVerifiedAtUtc = null;
            }

            // 9. Chỉ cập nhật các trường được phép
            user.Username = username;
            user.Email = email;
            user.FullName = command.FullName.Trim();

            user.PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber)
                ? null
                : command.PhoneNumber.Trim();

            user.DateOfBirth = command.DateOfBirth;
            user.Gender = command.Gender;
            user.UpdatedAtUtc = DateTime.UtcNow;

            // 10. Lưu thay đổi
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
