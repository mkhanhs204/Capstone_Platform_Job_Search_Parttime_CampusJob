using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount;

public class UpdateUserAccountHandler
{
    private readonly IUserAccountRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly UpdateUserAccountValidator _validator;
    private readonly IAuthSessionService _sessions;

    public UpdateUserAccountHandler(
        IUserAccountRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        UpdateUserAccountValidator validator,
        IAuthSessionService sessions)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
        _sessions = sessions;
    }

    public async Task<Result> HandleAsync(
        UpdateUserAccountCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra người gọi đã đăng nhập
        var currentUserId = _currentUser.UserId;

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        // 2. Chỉ Admin đang hoạt động được sửa tài khoản
        var access = await _repository.GetAccessAsync(currentUserId, cancellationToken);

        if (access == null ||
            access.Status != AccountStatus.Active ||
            !string.Equals(access.Role, "ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.AdminAccessRequired);
        }

        // 3. Kiểm tra dữ liệu đầu vào
        _validator.Validate(command);
        using var auditScope = AuditLog.Begin((AuditLog.Current ?? new()) with { Reason = command.Reason?.Trim() });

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
            throw new AppException(ErrorCode.UserAccountNotFound);
        }

        // 5. Chuẩn hóa thông tin
        var username = command.Username.Trim();
        var email = command.Email.Trim().ToLowerInvariant();

        // 6. Kiểm tra username có thuộc tài khoản khác không
        var usernameExists = await _repository.ExistsByUsernameExceptUserAsync(
            username,
            user.Id,
            cancellationToken
        );

        if (usernameExists)
        {
            throw new AppException(ErrorCode.UsernameAlreadyExists);
        }

        // 7. Kiểm tra email có thuộc tài khoản khác không
        var emailExists = await _repository.ExistsByEmailExceptUserAsync(
            email,
            user.Id,
            cancellationToken
        );

        if (emailExists)
        {
            throw new AppException(ErrorCode.EmailAlreadyExists);
        }

        var role = command.Role == null ? null : await _repository.GetRoleByNameAsync(
            command.Role.Trim().ToUpperInvariant(), cancellationToken)
            ?? throw new AppException(ErrorCode.RoleNotFound);
        var roleChanged = role != null && role.Id != user.RoleId;
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        var revokeSessions = roleChanged || emailChanged;

        if (roleChanged)
        {
            await _repository.EnsureRoleProfileAsync(user.Id, role!.Name, cancellationToken);
        }

        if (revokeSessions)
        {
            // Fail before saving if the old authorization version cannot be invalidated.
            await _sessions.IncrementUserAuthVersionAsync(user.Id, cancellationToken);
        }

        if (roleChanged)
        {
            user.RoleId = role!.Id;
            user.Role = role;
        }

        // 8. Nếu email thay đổi, xóa thông tin xác minh email cũ
        if (emailChanged)
        {
            user.EmailVerifiedAtUtc = null;
        }

        user.AccountStatus = UserAccountStatusRules.EffectiveStatus(user.AccountStatus, user.EmailVerifiedAtUtc);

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

        if (revokeSessions)
        {
            // Also revoke sessions issued while the database change was being committed.
            await _sessions.RevokeAllUserSessionsAsync(user.Id, cancellationToken);
        }

        return Result.Success();
    }
}
