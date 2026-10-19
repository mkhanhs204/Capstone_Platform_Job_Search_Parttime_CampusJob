using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus
{
    public class UpdateUserAccountStatusHandler
    {
        private readonly IUserAccountRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly UpdateUserAccountStatusValidator _validator;

        public UpdateUserAccountStatusHandler(
            IUserAccountRepository repository,
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            UpdateUserAccountStatusValidator validator)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _validator = validator;
        }

        public async Task<Result> HandleAsync(
            UpdateUserAccountStatusCommand command,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập
            var currentUserId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(currentUserId))
            {
                throw new ForbiddenException();
            }

            // 2. Chỉ Admin đang hoạt động được thực hiện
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
                throw new ForbiddenException("Chỉ tài khoản Quản trị viên (Admin) đang hoạt động mới có quyền thay đổi trạng thái tài khoản.");
            }

            // 3. Kiểm tra dữ liệu đầu vào
            _validator.Validate(command);

            // 4. Lấy tài khoản thuộc phạm vi quản lý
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

            // 5. Chuyển trạng thái đầu vào sang enum
            var newStatus = command.Status.Trim().ToUpperInvariant() switch
            {
                "ACTIVE" => AccountStatus.Active,
                "SUSPENDED" => AccountStatus.Suspended,
                "BLOCKED" => AccountStatus.Blocked,
                "DEACTIVATED" => AccountStatus.Deactivated,

                _ => throw new InvalidOperationException(
                    "Trạng thái không hợp lệ sau bước kiểm tra."
                )
            };

            // 6. Không tạo lịch sử nếu trạng thái không thay đổi
            if (user.AccountStatus == newStatus)
            {
                return Result.Failure(
                    "Tài khoản đang ở trạng thái này."
                );
            }

            // 7. Lưu trạng thái cũ trước khi cập nhật
            var previousStatus = user.AccountStatus;
            var now = DateTime.UtcNow;

            user.AccountStatus = newStatus;
            user.UpdatedAtUtc = now;

            // 8. Tạo bản ghi lịch sử
            var moderationAction = new ModerationAction
            {
                ModeratorId = currentUserId,
                ContentType = ModerationActionContentType.User,
                TargetId = user.Id,
                Action = ModerationActionAction.ChangeAccountStatus,

                PreviousStatus = ToStatusName(previousStatus),
                NewStatus = ToStatusName(newStatus),

                Reason = command.Reason.Trim(),
                CreatedAtUtc = now
            };

            await _repository.AddModerationActionAsync(
                moderationAction,
                cancellationToken
            );

            // 9. Lưu trạng thái và lịch sử cùng một lần
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }

        private static string ToStatusName(AccountStatus status)
        {
            return status switch
            {
                AccountStatus.PendingVerification => "PENDING_VERIFICATION",
                AccountStatus.Active => "ACTIVE",
                AccountStatus.Suspended => "SUSPENDED",
                AccountStatus.Blocked => "BLOCKED",
                AccountStatus.Deactivated => "DEACTIVATED",

                _ => throw new InvalidOperationException(
                    "Trạng thái tài khoản không được hỗ trợ."
                )
            };
        }
    }
}
