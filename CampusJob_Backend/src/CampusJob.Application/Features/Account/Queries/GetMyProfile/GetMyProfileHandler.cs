using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Account.DTOs;

namespace CampusJob.Application.Features.Account.Queries.GetMyProfile;

public class GetMyProfileHandler
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyProfileHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        GetMyProfileQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        var dto = new UserProfileDto(
            Id: user.Id,
            Username: user.Username,
            Email: user.Email,
            FullName: user.FullName,
            PhoneNumber: user.PhoneNumber,
            DateOfBirth: user.DateOfBirth,
            Gender: user.Gender,
            AvatarUrl: user.AvatarUrl,
            Role: user.Role?.Name ?? "UNKNOWN",
            AccountStatus: user.AccountStatus.ToString(),
            IsEmailVerified: user.EmailVerifiedAtUtc.HasValue,
            CreatedAtUtc: user.CreatedAtUtc,
            IsPhoneVerified: user.PhoneVerifiedAtUtc.HasValue
        );

        return Result<UserProfileDto>.Success(dto);
    }
}
