using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Authentication.Commands.ChangePassword;

public class ChangePasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;

    public ChangePasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(
        ChangePasswordCommand command,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        AuthValidationRules.ValidateChangePassword(command);

        if (command.CurrentPassword == command.NewPassword)
            throw new AppException(ErrorCode.NewPasswordMustDiffer);

        var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        if (!_passwordHasher.VerifyPassword(command.CurrentPassword, user.PasswordHash))
            throw new AppException(ErrorCode.CurrentPasswordIncorrect);

        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Password changed successfully. Please sign in again.");
    }
}
