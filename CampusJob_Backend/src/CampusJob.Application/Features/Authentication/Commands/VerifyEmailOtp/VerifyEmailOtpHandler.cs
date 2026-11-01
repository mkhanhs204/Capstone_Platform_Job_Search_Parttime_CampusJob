using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp
{
    public class VerifyEmailOtpHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuthSessionService _authSessionService;

        public VerifyEmailOtpHandler(IUserRepository userRepository, IUnitOfWork unitOfWork, IAuthSessionService authSessionService)
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _authSessionService = authSessionService;
        }

        public async Task<Result<string>> HandleAsync(VerifyEmailOtpCommand command, CancellationToken cancellationToken = default)
        {
            if (!AuthValidationRules.IsValidEmail(command.Email) || string.IsNullOrWhiteSpace(command.OtpCode))
                throw new AppException(ErrorCode.InvalidOrExpireOtp);

            var normalizedEmail = command.Email.Trim().ToLowerInvariant();

            var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(normalizedEmail, OtpPurpose.EmailVerification, command.OtpCode.Trim(), cancellationToken);

            if (!isOtpValid) throw new AppException(ErrorCode.InvalidOrExpireOtp);

            var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken) ?? throw new AppException(ErrorCode.InvalidOrExpireOtp);

            if (user.AccountStatus == AccountStatus.PendingVerification ||
                (user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc == null))
            {
                user.AccountStatus = AccountStatus.Active;
                user.EmailVerifiedAtUtc = DateTime.UtcNow;
                user.UpdatedAtUtc = DateTime.UtcNow;

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);
            return Result<string>.Success("Email verified successfully. Your account is now active.");
        }
    }
}
