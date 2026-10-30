using CampusJob.Application.Abstractions.Common;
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
    private readonly ICurrentUser? _currentUser;

    public ChangePasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService,
        ICurrentUser? currentUser = null)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        ChangePasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser?.UserId;
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        return await HandleInternalAsync(command, currentUserId, cancellationToken);
    }

    public async Task<Result<string>> HandleAsync(
        ChangePasswordCommand command,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        return await HandleInternalAsync(command, currentUserId, cancellationToken);
    }

    private async Task<Result<string>> HandleInternalAsync(
        ChangePasswordCommand command,
        string currentUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        AuthValidationRules.ValidateChangePassword(command);

        if (command.CurrentPassword == command.NewPassword)
            throw new AppException(ErrorCode.NewPasswordMustDiffer);

        var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        if (string.IsNullOrWhiteSpace(user.PasswordHash)
            || !_passwordHasher.VerifyPassword(command.CurrentPassword, user.PasswordHash))
            throw new AppException(ErrorCode.CurrentPasswordIncorrect);

        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Password changed successfully. Please sign in again.");
    }
}
