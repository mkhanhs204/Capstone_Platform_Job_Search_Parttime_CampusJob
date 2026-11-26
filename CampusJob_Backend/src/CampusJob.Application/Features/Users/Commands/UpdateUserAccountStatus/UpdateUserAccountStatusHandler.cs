using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;

public class UpdateUserAccountStatusHandler
{
    private readonly IUserAccountRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly UpdateUserAccountStatusValidator _validator;
    private readonly IAuthSessionService _sessions;
    private readonly IModerationNotificationService? _notificationService;

    public UpdateUserAccountStatusHandler(
        IUserAccountRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        UpdateUserAccountStatusValidator validator,
        IAuthSessionService sessions,
        IModerationNotificationService? notificationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
        _sessions = sessions;
        _notificationService = notificationService;
    }

    public async Task<Result> HandleAsync(
        UpdateUserAccountStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra người gọi đã đăng nhập
        var currentUserId = _currentUser.UserId;

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        // 2. Chỉ Admin hoặc Manager đang hoạt động được thực hiện (UC-75 & BR-32)
        var access = await _repository.GetAccessAsync(currentUserId, cancellationToken);
        if (access == null || access.Status != AccountStatus.Active)
        {
            throw new AppException(ErrorCode.AdminAccessRequired);
        }

        var isAdmin = string.Equals(access.Role, "ADMIN", StringComparison.OrdinalIgnoreCase);
        var isManager = string.Equals(access.Role, "MANAGER", StringComparison.OrdinalIgnoreCase);
        if (!isAdmin && !isManager)
        {
            throw new AppException(ErrorCode.AdminAccessRequired);
        }

        // 3. Kiểm tra dữ liệu đầu vào
        _validator.Validate(command);

        // 4. Không cho phép tự đổi trạng thái của chính mình
        if (command.UserId == currentUserId)
        {
            throw new AppException(ErrorCode.CannotChangeOwnStatus);
        }

        // 5. Lấy tài khoản thuộc phạm vi quản lý (BR-32: Admin -> Seeker/Recruiter/Manager; Manager -> Seeker/Recruiter)
        var allowedRoles = isAdmin
            ? new[] { "JOBSEEKER", "RECRUITER", "MANAGER" }
            : new[] { "JOBSEEKER", "RECRUITER" };

        var user = await _repository.GetForUpdateAsync(
            command.UserId,
            allowedRoles,
            cancellationToken
        );

        if (user == null)
        {
            // Nếu target tồn tại nhưng thuộc vai trò cao hơn / ngang cấp (ADMIN/MANAGER), trả 403 Forbidden (BR-32)
            var targetAccess = await _repository.GetAccessAsync(command.UserId, cancellationToken);
            if (targetAccess != null)
            {
                throw new AppException(ErrorCode.CannotModifyAdminAccount);
            }

            throw new AppException(ErrorCode.UserAccountNotFound);
        }

        // 6. Chuyển trạng thái đầu vào sang enum
        var newStatus = command.Status.Trim().ToUpperInvariant() switch
        {
            "ACTIVE" => AccountStatus.Active,
            "PENDING_VERIFICATION" => AccountStatus.PendingVerification,
            "SUSPENDED" => AccountStatus.Suspended,
            "BLOCKED" => AccountStatus.Blocked,
            "DEACTIVATED" => AccountStatus.Deactivated,
            _ => throw new InvalidOperationException("Invalid account status after validation.")
        };

        // 7. Không tạo lịch sử nếu trạng thái không thay đổi
        var previousStatus = UserAccountStatusRules.EffectiveStatus(user.AccountStatus, user.EmailVerifiedAtUtc);
        if (previousStatus == newStatus)
        {
            throw new AppException(ErrorCode.UserAccountAlreadyHasStatus);
        }

        if (!UserAccountStatusRules.CanTransition(previousStatus, newStatus, user.EmailVerifiedAtUtc))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.Status)] = [newStatus == AccountStatus.Active
                    ? "Tài khoản phải xác minh email trước khi chuyển sang Hoạt động."
                    : "Tài khoản đã xác minh email không thể chuyển về Chờ xác minh."]
            });
        }

        await _sessions.IncrementUserAuthVersionAsync(user.Id, cancellationToken);

        // 8. Lưu trạng thái cũ trước khi cập nhật
        var now = DateTime.UtcNow;

        user.AccountStatus = newStatus;
        user.UpdatedAtUtc = now;

        // Khi Admin mở khóa tài khoản Nhà tuyển dụng bị khóa, đặt lại bộ đếm cảnh cáo từ chối tin về 0
        if (previousStatus == AccountStatus.Blocked
            && newStatus == AccountStatus.Active
            && user.Recruiter is not null
            && user.Recruiter.JobRejectionWarningCount > 0)
        {
            user.Recruiter.JobRejectionWarningCount = 0;
        }

        // 9. Tạo bản ghi lịch sử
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

        await _repository.AddModerationActionAsync(moderationAction, cancellationToken);

        // 10. Lưu trạng thái và lịch sử cùng một lần
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 11. Gửi thông báo (trong app + email) kèm lý do cho người dùng bị đổi trạng thái
        if (_notificationService is not null)
        {
            await _notificationService.NotifyUserAccountStatusChangedAsync(
                user.Id,
                user.Email,
                string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                newStatus,
                moderationAction.Reason,
                cancellationToken);
        }

        await _sessions.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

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
            _ => throw new InvalidOperationException("Unsupported account status.")
        };
    }
}
