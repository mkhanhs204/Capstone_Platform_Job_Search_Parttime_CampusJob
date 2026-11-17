using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Account.DTOs;
using CampusJob.Application.Features.Authentication;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Account.Commands.UpdateProfile;

public class UpdateMyProfileHandler
{
    private static readonly Regex VietnamPhoneRegex = new(@"^(0[3|5|7|8|9])[0-9]{8}$", RegexOptions.Compiled);

    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateMyProfileHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        UpdateMyProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validation Logic
        if (string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException(nameof(command.FullName), "Full name is required.");

        if (command.FullName.Trim().Length > 100)
            throw new ValidationException(nameof(command.FullName), "Full name must not exceed 100 characters.");

        string? normalizedPhone = null;
        if (!string.IsNullOrWhiteSpace(command.PhoneNumber))
        {
            var cleanedInput = command.PhoneNumber.Trim().Replace(" ", "").Replace("-", "");
            normalizedPhone = AuthValidationRules.NormalizeVietnamPhone(cleanedInput);
            if (!VietnamPhoneRegex.IsMatch(normalizedPhone))
                throw new ValidationException(nameof(command.PhoneNumber), "Phone number is invalid. It must be a 10-digit Vietnamese mobile number (e.g. 0901234567).");
        }

        if (command.DateOfBirth.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (command.DateOfBirth.Value > today)
                throw new ValidationException(nameof(command.DateOfBirth), "Date of birth cannot be in the future.");

            var age = today.Year - command.DateOfBirth.Value.Year;
            if (command.DateOfBirth.Value > today.AddYears(-age)) age--;

            if (age < 15 || age > 100)
                throw new ValidationException(nameof(command.DateOfBirth), "Age must be between 15 and 100 years old.");
        }

        if (command.Gender.HasValue && !Enum.IsDefined(typeof(Gender), command.Gender.Value))
            throw new ValidationException(nameof(command.Gender), "Invalid gender value.");

        // 2. Lấy dữ liệu và Cập nhật
        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        user.FullName = command.FullName.Trim();
        user.PhoneNumber = normalizedPhone;
        user.DateOfBirth = command.DateOfBirth;
        user.Gender = command.Gender;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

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
            CreatedAtUtc: user.CreatedAtUtc
        );

        return Result<UserProfileDto>.Success(dto);
    }
}
