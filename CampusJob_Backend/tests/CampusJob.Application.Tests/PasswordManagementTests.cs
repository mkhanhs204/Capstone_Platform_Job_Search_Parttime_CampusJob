using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class PasswordManagementTests
{
    private static User CreateActiveUser() => new()
    {
        Id = "user-100",
        Username = "student100",
        Email = "student100@campusjob.vn",
        PasswordHash = "HASHED_OldPass@123",
        FullName = "Le Van C",
        AccountStatus = AccountStatus.Active,
        RoleId = 1,
        Role = new Role { Id = 1, Name = "JOBSEEKER" }
    };

    // =========================================================================
    // PHẦN 1: UNIT TEST CHO FORGOT PASSWORD (ForgotPasswordHandler)
    // =========================================================================

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-email-format")]
    public void ValidateForgotPassword_ShouldThrowValidationException_WhenEmailIsInvalid(string invalidEmail)
    {
        var command = new ForgotPasswordCommand { Email = invalidEmail };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateForgotPassword(command));

        Assert.True(ex.Errors.ContainsKey(nameof(ForgotPasswordCommand.Email)));
    }

    [Fact]
    public async Task ForgotPassword_ShouldGenerateOtpAndSendEmail_WhenUserIsActive()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ForgotPasswordHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ForgotPasswordCommand { Email = "  Student100@CampusJob.VN  " };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student100@campusjob.vn", fakeSession.LastEmailForOtp);
        Assert.Equal(OtpPurpose.PasswordReset, fakeSession.LastOtpPurpose);
        Assert.Equal("student100@campusjob.vn", fakeEmail.LastRecipient);
        Assert.Equal("Le Van C", fakeEmail.LastRecipientName);
        Assert.Equal("987654", fakeEmail.LastOtpCode);
        Assert.Equal(OtpPurpose.PasswordReset, fakeEmail.LastOtpPurpose);
    }

    [Fact]
    public async Task ForgotPassword_ShouldNotSendEmail_WhenUserDoesNotExist_AntiEnumeration()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ForgotPasswordHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ForgotPasswordCommand { Email = "ghost@campusjob.vn" };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(fakeSession.LastEmailForOtp);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Theory]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task ForgotPassword_ShouldNotSendEmail_WhenUserIsNotActive(AccountStatus status)
    {
        // Arrange
        var nonActiveUser = CreateActiveUser();
        nonActiveUser.AccountStatus = status;

        var fakeRepo = new FakeUserRepository { ExistingUser = nonActiveUser };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ForgotPasswordHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ForgotPasswordCommand { Email = "student100@campusjob.vn" };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(fakeSession.LastEmailForOtp);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task ForgotPassword_ShouldThrowEmailSendingFailed_WhenEmailServiceFails()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender { ThrowEmailFailed = true };

        var handler = new ForgotPasswordHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ForgotPasswordCommand { Email = "student100@campusjob.vn" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.EmailSendingFailed, ex.ErrorCode);
    }

    // =========================================================================
    // PHẦN 2: UNIT TEST CHO RESET PASSWORD (ResetPasswordHandler)
    // =========================================================================

    [Fact]
    public void ValidateResetPassword_ShouldThrowValidationException_WhenFieldsAreInvalid()
    {
        var command = new ResetPasswordCommand
        {
            Email = "bad-email",
            OtpCode = "",
            NewPassword = "weak",
            ConfirmNewPassword = "mismatch"
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateResetPassword(command));

        Assert.True(ex.Errors.ContainsKey(nameof(ResetPasswordCommand.Email)));
        Assert.True(ex.Errors.ContainsKey(nameof(ResetPasswordCommand.OtpCode)));
        Assert.True(ex.Errors.ContainsKey(nameof(ResetPasswordCommand.NewPassword)));
        Assert.True(ex.Errors.ContainsKey(nameof(ResetPasswordCommand.ConfirmNewPassword)));
    }

    [Fact]
    public async Task ResetPassword_ShouldRevokeAllSessionsAndUpdatePassword_WhenOtpIsValid()
    {
        // Arrange
        var user = CreateActiveUser();
        var fakeRepo = new FakeUserRepository { ExistingUser = user };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new ResetPasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ResetPasswordCommand
        {
            Email = "  Student100@CampusJob.VN ",
            OtpCode = " 987654 ",
            NewPassword = "NewPassword@2026",
            ConfirmNewPassword = "NewPassword@2026"
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student100@campusjob.vn", fakeSession.LastVerifiedEmail);
        Assert.Equal(OtpPurpose.PasswordReset, fakeSession.LastVerifiedPurpose);
        Assert.Equal("987654", fakeSession.LastVerifiedOtpCode);

        // Đảm bảo thu hồi toàn bộ phiên cũ trên Redis và cập nhật mật khẩu mới vào DB
        Assert.Equal("user-100", fakeSession.RevokedAllSessionsUserId);
        Assert.Equal("HASHED_NewPassword@2026", user.PasswordHash);
        Assert.Equal(1, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ResetPassword_ShouldThrowInvalidOrExpireOtp_WhenOtpIsInvalid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = false };

        var handler = new ResetPasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ResetPasswordCommand
        {
            Email = "student100@campusjob.vn",
            OtpCode = "000000",
            NewPassword = "NewPassword@2026",
            ConfirmNewPassword = "NewPassword@2026"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidOrExpireOtp, ex.ErrorCode);
        Assert.Null(fakeSession.RevokedAllSessionsUserId);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ResetPassword_ShouldThrowInvalidOrExpireOtp_WhenUserDoesNotExist()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new ResetPasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ResetPasswordCommand
        {
            Email = "ghost@campusjob.vn",
            OtpCode = "987654",
            NewPassword = "NewPassword@2026",
            ConfirmNewPassword = "NewPassword@2026"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidOrExpireOtp, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    // =========================================================================
    // PHẦN 3: UNIT TEST CHO CHANGE PASSWORD (ChangePasswordHandler)
    // =========================================================================

    [Fact]
    public void ValidateChangePassword_ShouldThrowValidationException_WhenFieldsAreInvalid()
    {
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "",
            NewPassword = "weak",
            ConfirmNewPassword = "mismatch"
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateChangePassword(command));

        Assert.True(ex.Errors.ContainsKey(nameof(ChangePasswordCommand.CurrentPassword)));
        Assert.True(ex.Errors.ContainsKey(nameof(ChangePasswordCommand.NewPassword)));
        Assert.True(ex.Errors.ContainsKey(nameof(ChangePasswordCommand.ConfirmNewPassword)));
    }

    [Fact]
    public async Task ChangePassword_ShouldRevokeAllSessionsAndUpdatePassword_WhenCurrentPasswordIsCorrect()
    {
        // Arrange
        var user = CreateActiveUser();
        var fakeRepo = new FakeUserRepository { ExistingUser = user };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026"
        };

        // Act
        var result = await handler.HandleAsync(command, currentUserId: "user-100");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("user-100", fakeSession.RevokedAllSessionsUserId);
        Assert.Equal("HASHED_NewPass@2026", user.PasswordHash);
        Assert.Equal(1, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_ShouldKeepCurrentSessionAndRevokeOthers_WhenStaySignedInIsTrue()
    {
        // Arrange
        var user = CreateActiveUser();
        var fakeRepo = new FakeUserRepository { ExistingUser = user };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeToken = new FakeTokenService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeToken);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026",
            StaySignedIn = true
        };

        // Act
        var result = await handler.HandleAsync(command, currentUserId: "user-100", currentSessionId: "session-current-123");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.StayedSignedIn);
        Assert.Equal("fake-jwt-access-token", result.Value.AccessToken);
        Assert.NotNull(result.Value.RefreshToken);
        Assert.Equal("user-100", fakeSession.RevokedOtherSessionsUserId);
        Assert.Equal("session-current-123", fakeSession.RevokedOtherSessionsCurrentSid);
        Assert.Equal("HASHED_NewPass@2026", user.PasswordHash);
        Assert.Equal(1, fakeUow.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ChangePassword_ShouldThrowAuthenticationRequired_WhenCurrentUserIdIsEmpty(string emptyUserId)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command, emptyUserId));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_ShouldThrowNewPasswordMustDiffer_WhenNewPasswordEqualsCurrentPassword()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "SamePass@123",
            NewPassword = "SamePass@123",
            ConfirmNewPassword = "SamePass@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command, "user-100"));
        Assert.Equal(ErrorCode.NewPasswordMustDiffer, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_ShouldThrowCurrentPasswordIncorrect_WhenCurrentPasswordIsWrong()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "WrongCurrentPass@999",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command, "user-100"));
        Assert.Equal(ErrorCode.CurrentPasswordIncorrect, ex.ErrorCode);
        Assert.Null(fakeSession.RevokedAllSessionsUserId);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task ChangePassword_ShouldThrowAuthenticationRequired_WhenUserNotFoundInDatabase()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();

        var handler = new ChangePasswordHandler(fakeRepo, fakeUow, fakeHasher, fakeSession);
        var command = new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command, "user-100"));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GoogleOnlyAccountCannotChangeAnUnconfiguredPassword(string? passwordHash)
    {
        var user = CreateActiveUser();
        user.GoogleSubject = "google-user-100";
        user.PasswordHash = passwordHash;
        var unitOfWork = new FakeUnitOfWork();
        var hasher = new FakePasswordHasher();
        var sessions = new FakeAuthSessionService();
        var handler = new ChangePasswordHandler(
            new FakeUserRepository { ExistingUser = user }, unitOfWork, hasher, sessions);

        var exception = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@2026",
            ConfirmNewPassword = "NewPass@2026"
        }, user.Id));

        Assert.Same(ErrorCode.CurrentPasswordIncorrect, exception.ErrorCode);
        Assert.Equal(passwordHash, user.PasswordHash);
        Assert.Equal(0, hasher.VerifyCalls);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
        Assert.Null(sessions.RevokedAllSessionsUserId);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? ExistingUser { get; set; }

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult<Role?>(null);

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public int VerifyCalls { get; private set; }
        public string HashPassword(string password) => $"HASHED_{password}";
        public bool VerifyPassword(string password, string passwordHash)
        {
            VerifyCalls++;
            return passwordHash == $"HASHED_{password}";
        }
    }

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public bool OtpVerifyResult { get; set; } = true;

        public string? LastEmailForOtp { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }

        public string? LastVerifiedEmail { get; private set; }
        public OtpPurpose? LastVerifiedPurpose { get; private set; }
        public string? LastVerifiedOtpCode { get; private set; }
        public string? RevokedAllSessionsUserId { get; private set; }
        public string? RevokedOtherSessionsUserId { get; private set; }
        public string? RevokedOtherSessionsCurrentSid { get; private set; }

        public Task<long> RevokeOtherUserSessionsAsync(string userId, string currentSessionId, CancellationToken cancellationToken = default)
        {
            RevokedOtherSessionsUserId = userId;
            RevokedOtherSessionsCurrentSid = currentSessionId;
            return Task.FromResult(3L);
        }

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            LastEmailForOtp = email;
            LastOtpPurpose = purpose;
            return Task.FromResult("987654");
        }

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
        {
            LastVerifiedEmail = email;
            LastVerifiedPurpose = purpose;
            LastVerifiedOtpCode = otpCode;
            return Task.FromResult(OtpVerifyResult);
        }

        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            RevokedAllSessionsUserId = userId;
            return Task.CompletedTask;
        }

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(1L);

        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(2L);

        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AuthSessionData?>(null);

        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeTokenService : ITokenService
    {
        public int AccessTokenExpirySeconds => 900;

        public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion) =>
            "fake-jwt-access-token";

        public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null) =>
            new(
                SessionId: existingSessionId ?? "sid-001",
                RawToken: "sid-001.secret-xyz",
                HashedToken: "hashed-refresh-token",
                ExpiresAtUtc: existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7));

        public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string tokenHash)
        {
            sessionId = "sid-001";
            tokenHash = "hashed-refresh-token";
            return true;
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool ThrowEmailFailed { get; set; }
        public string? LastRecipient { get; private set; }
        public string? LastRecipientName { get; private set; }
        public string? LastOtpCode { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }
        public string? LastSubject { get; private set; }
        public string? LastBody { get; private set; }

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (ThrowEmailFailed)
                throw new AppException(ErrorCode.EmailSendingFailed);

            LastRecipient = to;
            LastSubject = subject;
            LastBody = htmlBody;
            return Task.CompletedTask;
        }

        public Task SendOtpEmailAsync(
            string to,
            string? recipientName,
            string otpCode,
            OtpPurpose purpose,
            CancellationToken cancellationToken = default)
        {
            if (ThrowEmailFailed)
                throw new AppException(ErrorCode.EmailSendingFailed);

            LastRecipient = to;
            LastRecipientName = recipientName;
            LastOtpCode = otpCode;
            LastOtpPurpose = purpose;
            return Task.CompletedTask;
        }
    }
}
