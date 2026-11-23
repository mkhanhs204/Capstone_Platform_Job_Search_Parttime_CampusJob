using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount;

public record CreateUserAccountResult(string Id, bool VerificationEmailSent);

public class CreateUserAccountHandler
{
    private readonly IUserAccountRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly CreateUserAccountValidator _validator;
    private readonly IAuthSessionService? _authSessionService;
    private readonly IEmailSender? _emailSender;
    private readonly ILogger<CreateUserAccountHandler>? _logger;

    public CreateUserAccountHandler(
        IUserAccountRepository repository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        CreateUserAccountValidator validator,
        IAuthSessionService? authSessionService = null,
        IEmailSender? emailSender = null,
        ILogger<CreateUserAccountHandler>? logger = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _validator = validator;
        _authSessionService = authSessionService;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<Result<CreateUserAccountResult>> HandleAsync(CreateUserAccountCommand command, CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra người gọi đã đăng nhập
        var currentUserId = _currentUser.UserId;

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        // 2. Chỉ Admin đang hoạt động được tạo tài khoản
        var access = await _repository.GetAccessAsync(currentUserId, cancellationToken);

        if (access == null ||
            access.Status != AccountStatus.Active ||
            !string.Equals(access.Role, "ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.AdminAccessRequired);
        }

        // 3. Kiểm tra dữ liệu đầu vào
        _validator.Validate(command);

        // 4. Chuẩn hóa thông tin; không Trim mật khẩu
        var username = command.Username.Trim();
        var email = command.Email.Trim().ToLowerInvariant();
        var roleName = command.Role.Trim().ToUpperInvariant();

        // 5. Kiểm tra username đã được sử dụng chưa
        var usernameExists = await _repository.ExistsByUsernameAsync(username, cancellationToken);
        if (usernameExists)
        {
            throw new AppException(ErrorCode.UsernameAlreadyExists);
        }

        // 6. Kiểm tra email đã được sử dụng chưa
        var emailExists = await _repository.ExistsByEmailAsync(email, cancellationToken);
        if (emailExists)
        {
            throw new AppException(ErrorCode.EmailAlreadyExists);
        }

        // 7. Lấy RoleId từ database
        var role = await _repository.GetRoleByNameAsync(roleName, cancellationToken);
        if (role == null)
        {
            throw new AppException(ErrorCode.RoleNotFound);
        }

        // 8. Tạo tài khoản
        var now = DateTime.UtcNow;

        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = username,
            Email = email,
            FullName = command.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
            PasswordHash = _passwordHasher.HashPassword(command.Password),
            RoleId = role.Id,
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        // 9. Đưa tài khoản vào DbContext
        await _repository.AddAsync(user, cancellationToken);
        await _repository.EnsureRoleProfileAsync(user.Id, roleName, cancellationToken);

        // 10. Lưu xuống database
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 11. Gửi mã OTP xác minh về email người dùng để kích hoạt tài khoản
        var verificationEmailSent = false;
        if (_authSessionService is not null && _emailSender is not null)
        {
            try
            {
                var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                    email,
                    OtpPurpose.EmailVerification,
                    cancellationToken);

                await _emailSender.SendOtpEmailAsync(
                    email,
                    user.FullName,
                    otpCode,
                    OtpPurpose.EmailVerification,
                    cancellationToken);

                verificationEmailSent = true;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(
                    ex,
                    "Account {UserId} created in PendingVerification, but failed to send initial verification OTP email to {Email}.",
                    user.Id,
                    email);
            }
        }

        // 12. Trả về ID và trạng thái gửi email xác minh
        return Result<CreateUserAccountResult>.Success(new CreateUserAccountResult(user.Id, verificationEmailSent));
    }
}
