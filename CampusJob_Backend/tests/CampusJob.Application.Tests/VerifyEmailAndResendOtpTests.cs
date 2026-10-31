using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class VerifyEmailAndResendOtpTests
{
    // =========================================================================
    // PHẦN 1: UNIT TEST CHO VERIFY EMAIL OTP (VerifyEmailOtpHandler)
    // =========================================================================

    [Theory]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Active)]
    public async Task VerifyEmailOtp_ShouldActivateAccount_WhenOtpIsValidAndEmailIsUnverified(AccountStatus status)
    {
        // Arrange
        var pendingUser = new User
        {
            Id = "user-001",
            Username = "student01",
            Email = "student01@campusjob.vn",
            FullName = "Nguyen Van A",
            AccountStatus = status,
            EmailVerifiedAtUtc = null
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new VerifyEmailOtpHandler(fakeRepo, fakeUow, fakeSession);
        var command = new VerifyEmailOtpCommand
        {
            Email = "  Student01@CampusJob.VN  ",
            OtpCode = " 123456 "
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Active, pendingUser.AccountStatus);
        Assert.NotNull(pendingUser.EmailVerifiedAtUtc);
        Assert.Equal(1, fakeUow.SaveChangesCount);

        // Kiểm tra tham số truyền vào IAuthSessionService đã được chuẩn hóa
        Assert.Equal("student01@campusjob.vn", fakeSession.LastVerifiedEmail);
        Assert.Equal(OtpPurpose.EmailVerification, fakeSession.LastVerifiedPurpose);
        Assert.Equal("123456", fakeSession.LastVerifiedOtpCode);
        Assert.Equal("user-001", fakeSession.LastUserIdForAuthVersion);
    }

    [Fact]
    public async Task VerifyEmailOtp_ShouldNotSaveAgain_WhenUserIsAlreadyActive()
    {
        // Arrange
        var activeUser = new User
        {
            Id = "user-002",
            Username = "student02",
            Email = "student02@campusjob.vn",
            AccountStatus = AccountStatus.Active,
            EmailVerifiedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = activeUser };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new VerifyEmailOtpHandler(fakeRepo, fakeUow, fakeSession);
        var command = new VerifyEmailOtpCommand
        {
            Email = "student02@campusjob.vn",
            OtpCode = "123456"
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(0, fakeUow.SaveChangesCount);
        Assert.Equal("user-002", fakeSession.LastUserIdForAuthVersion);
    }

    [Theory]
    [InlineData("", "123456")]
    [InlineData("   ", "123456")]
    [InlineData("not-an-email", "123456")]
    [InlineData("student01@campusjob.vn", "")]
    [InlineData("student01@campusjob.vn", "   ")]
    public async Task VerifyEmailOtp_ShouldThrowAppException_WhenEmailOrOtpFormatIsInvalid(string email, string otpCode)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService();

        var handler = new VerifyEmailOtpHandler(fakeRepo, fakeUow, fakeSession);
        var command = new VerifyEmailOtpCommand
        {
            Email = email,
            OtpCode = otpCode
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(1009, ex.ErrorCode.Code); // ErrorCode.InvalidOrExpireOtp (1009)
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task VerifyEmailOtp_ShouldThrowAppException_WhenOtpIsWrongOrExpired()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = false };

        var handler = new VerifyEmailOtpHandler(fakeRepo, fakeUow, fakeSession);
        var command = new VerifyEmailOtpCommand
        {
            Email = "student01@campusjob.vn",
            OtpCode = "999999"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(1009, ex.ErrorCode.Code);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task VerifyEmailOtp_ShouldThrowAppException_WhenUserNotFoundInDatabase()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new VerifyEmailOtpHandler(fakeRepo, fakeUow, fakeSession);
        var command = new VerifyEmailOtpCommand
        {
            Email = "ghost@campusjob.vn",
            OtpCode = "123456"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(1009, ex.ErrorCode.Code);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    // =========================================================================
    // PHẦN 2: UNIT TEST CHO RESEND OTP (ResendOtpHandler)
    // =========================================================================

    [Theory]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Active)]
    public async Task ResendOtp_ShouldGenerateAndSendNewOtp_WhenEmailIsUnverified(AccountStatus status)
    {
        // Arrange
        var pendingUser = new User
        {
            Id = "user-001",
            FullName = "Nguyen Van A",
            Email = "student01@campusjob.vn",
            AccountStatus = status
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ResendOtpCommand { Email = "  Student01@CampusJob.VN  " };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student01@campusjob.vn", fakeSession.LastEmailForOtp);
        Assert.Equal(OtpPurpose.EmailVerification, fakeSession.LastOtpPurpose);
        Assert.Equal("student01@campusjob.vn", fakeEmail.LastRecipient);
        Assert.Equal("Nguyen Van A", fakeEmail.LastRecipientName);
        Assert.Equal("654321", fakeEmail.LastOtpCode);
        Assert.Equal(OtpPurpose.EmailVerification, fakeEmail.LastOtpPurpose);
    }

    [Fact]
    public async Task ResendOtp_ShouldNotSendEmail_WhenUserDoesNotExist_AntiEnumeration()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ResendOtpCommand { Email = "unknown@campusjob.vn" };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert: Vẫn trả về thành công để chống dò quét email, nhưng không sinh OTP và không gửi mail
        Assert.True(result.IsSuccess);
        Assert.Null(fakeSession.LastEmailForOtp);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task ResendOtp_ShouldNotSendEmail_WhenUserIsAlreadyActive()
    {
        // Arrange
        var activeUser = new User
        {
            Id = "user-001",
            Email = "active@campusjob.vn",
            AccountStatus = AccountStatus.Active,
            EmailVerifiedAtUtc = DateTime.UtcNow
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = activeUser };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ResendOtpCommand { Email = "active@campusjob.vn" };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(fakeSession.LastEmailForOtp);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task ResendOtp_ShouldThrowAppException_WhenRequestedWithin60SecondsCooldown()
    {
        // Arrange
        var pendingUser = new User
        {
            Id = "user-001",
            Email = "student01@campusjob.vn",
            AccountStatus = AccountStatus.PendingVerification
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeSession = new FakeAuthSessionService { ThrowCooldownException = true };
        var fakeEmail = new FakeEmailSender();

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ResendOtpCommand { Email = "student01@campusjob.vn" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.OtpRateLimitExceeded, ex.ErrorCode);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task ResendOtp_ShouldThrowEmailSendingFailed_WhenEmailServiceFails()
    {
        // Arrange
        var pendingUser = new User
        {
            Id = "user-001",
            FullName = "Nguyen Van A",
            Email = "student01@campusjob.vn",
            AccountStatus = AccountStatus.PendingVerification
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender { ThrowEmailFailed = true };

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail);
        var command = new ResendOtpCommand { Email = "student01@campusjob.vn" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.EmailSendingFailed, ex.ErrorCode);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task Verification_DoesNotUnlockRestrictedAccounts(AccountStatus status)
    {
        var user = new User { Id = "restricted", Email = "restricted@campusjob.vn", AccountStatus = status };
        var repository = new FakeUserRepository { ExistingUser = user };
        var session = new FakeAuthSessionService { OtpVerifyResult = true };
        var email = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();

        await new ResendOtpHandler(repository, session, email)
            .HandleAsync(new ResendOtpCommand { Email = user.Email });
        Assert.Null(email.LastRecipient);
        await new VerifyEmailOtpHandler(repository, unitOfWork, session)
            .HandleAsync(new VerifyEmailOtpCommand { Email = user.Email, OtpCode = "123456" });
        Assert.Equal(status, user.AccountStatus);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? ExistingUser { get; set; }

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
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

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public bool OtpVerifyResult { get; set; } = true;
        public bool ThrowCooldownException { get; set; }

        public string? LastEmailForOtp { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }

        public string? LastVerifiedEmail { get; private set; }
        public OtpPurpose? LastVerifiedPurpose { get; private set; }
        public string? LastVerifiedOtpCode { get; private set; }
        public string? LastUserIdForAuthVersion { get; private set; }

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            if (ThrowCooldownException)
                throw new AppException(ErrorCode.OtpRateLimitExceeded);

            LastEmailForOtp = email;
            LastOtpPurpose = purpose;
            return Task.FromResult("654321");
        }

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
        {
            LastVerifiedEmail = email;
            LastVerifiedPurpose = purpose;
            LastVerifiedOtpCode = otpCode;
            return Task.FromResult(OtpVerifyResult);
        }

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        {
            LastUserIdForAuthVersion = userId;
            return Task.FromResult(1L);
        }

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

        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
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
