using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Authentication.Commands.Register
{
    public class RegisterHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IAuthSessionService _authSessionService;
        private readonly IEmailSender _emailSender;

        public RegisterHandler(IUserRepository userRepository, IUnitOfWork unitOfWork, IPasswordHasher passwordHasher, IAuthSessionService authSessionService, IEmailSender emailSender)
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _authSessionService = authSessionService;
            _emailSender = emailSender;
        }

        public async Task<Result<RegisterResultDto>> HandleAsync(RegisterCommand command, CancellationToken cancellationToken = default)
        {
            AuthValidationRules.ValidateRegister(command);

            var normalizedEmail = command.Email.Trim().ToLowerInvariant();
            var normalizedUsername = command.Username.Trim();
            var normalizedRole = command.AccountType.Trim().ToUpperInvariant();

            if (await _userRepository.ExistsByEmailAsync(normalizedEmail, cancellationToken))
                throw new AppException(ErrorCode.EmailAlreadyExists);

            if (await _userRepository.ExistsByUsernameAsync(normalizedUsername, cancellationToken))
                throw new AppException(ErrorCode.UsernameAlreadyExists);

            var role = await _userRepository.GetRoleByNameAsync(normalizedRole, cancellationToken)
            ?? throw new AppException(ErrorCode.InvalidRegistrationRole);

            var nowUtc = DateTime.UtcNow;

            var userId = Guid.NewGuid().ToString();

            var user = new User
            {
                Id = userId,
                Username = normalizedUsername,
                Email = normalizedEmail,
                PasswordHash = _passwordHasher.HashPassword(command.Password),
                FullName = command.FullName.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
                AccountStatus = AccountStatus.PendingVerification,
                RoleId = role.Id,
                CreatedAtUtc = nowUtc,
                UpdatedAtUtc = nowUtc
            };

            await _userRepository.AddUserAsync(user, cancellationToken);

            // Khởi tạo hồ sơ tương ứng với tọa độ mặc định (vì cột location là NOT NULL trong MySQL)
            var defaultLocation = new Point(105.8342, 21.0278) { SRID = 4326 };
            if (normalizedRole == "JOBSEEKER")
            {
                await _userRepository.AddJobSeekerProfileAsync(new JobSeeker
                {
                    Id = userId,
                    Location = defaultLocation,
                    ProfileVisibility = ProfileVisibility.Hidden
                }, cancellationToken);
            }
            else
            {
                await _userRepository.AddRecruiterProfileAsync(
                    new Recruiter
                    {
                        Id = userId,
                        CompanyName = command.CompanyName!.Trim(),
                        Location = defaultLocation,
                        IsVerified = false
                    },
                    new RecruiterQuota
                    {
                        RecruiterId = userId,
                        NormalPostsRemaining = 0,
                        UrgentPostsRemaining = 0
                    },
                    cancellationToken);
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.EmailVerification,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã xác thực tài khoản (OTP)",
                $"Xin chào {user.FullName}, mã OTP kích hoạt tài khoản của bạn là: {otpCode} (hiệu lực 5 phút).",
                cancellationToken);

            return Result<RegisterResultDto>.Success(new RegisterResultDto(
                user.Id,
                user.Email,
                "PENDING_VERIFICATION",
                "Registration successful. Please check your email for the 6-digit OTP."));
        }
    }

}
