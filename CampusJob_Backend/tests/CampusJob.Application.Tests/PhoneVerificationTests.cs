using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class PhoneVerificationTests
{
    [Theory]
    [InlineData("+84901234567", "0901234567")]
    [InlineData("84987654321", "0987654321")]
    [InlineData("  0912345678  ", "0912345678")]
    public void NormalizeVietnamPhone_ShouldNormalizeTo10DigitLeadingZeroFormat(string rawPhone, string expectedPhone)
    {
        var actual = AuthValidationRules.NormalizeVietnamPhone(rawPhone);
        Assert.Equal(expectedPhone, actual);
    }

    [Fact]
    public async Task Register_WithSmsChannel_ShouldNormalizePhone_StoreOtpAndSendViaSms()
    {
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();
        var fakeSms = new FakeSmsSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail, fakeSms);
        var command = new RegisterCommand
        {
            FullName = "Nguyen Van A",
            Username = "nguyenvana",
            Email = "student01@campusjob.vn",
            PhoneNumber = "+84901888484",
            AccountType = "JOBSEEKER",
            Password = "Password@123",
            ConfirmPassword = "Password@123",
            AgreeTerms = true,
            OtpChannel = "SMS"
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("PENDING_VERIFICATION", result.Value.AccountStatus);
        Assert.Equal("0901888484", fakeRepo.AddedUser?.PhoneNumber);
        Assert.Equal("0901888484", fakeSession.LastIdentifierForOtp);
        Assert.Equal(OtpPurpose.PhoneVerification, fakeSession.LastOtpPurpose);
        Assert.Equal("0901888484", fakeSms.LastPhoneNumber);
        Assert.Equal("654321", fakeSms.LastOtpCode);
        Assert.Equal(OtpPurpose.PhoneVerification, fakeSms.LastPurpose);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public void Register_WithSmsChannel_ShouldThrowValidationException_WhenPhoneNumberIsMissing()
    {
        var command = new RegisterCommand
        {
            FullName = "Nguyen Van A",
            Username = "nguyenvana",
            Email = "student01@campusjob.vn",
            PhoneNumber = null,
            AccountType = "JOBSEEKER",
            Password = "Password@123",
            ConfirmPassword = "Password@123",
            AgreeTerms = true,
            OtpChannel = "SMS"
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));
        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.PhoneNumber)));
    }

    [Fact]
    public async Task ResendOtp_WithSmsChannel_ShouldSendSmsOtpToUserPhone()
    {
        var pendingUser = new User
        {
            Id = "user-001",
            Email = "student01@campusjob.vn",
            PhoneNumber = "+84912345678",
            AccountStatus = AccountStatus.PendingVerification
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();
        var fakeSms = new FakeSmsSender();

        var handler = new ResendOtpHandler(fakeRepo, fakeSession, fakeEmail, fakeSms);
        var command = new ResendOtpCommand
        {
            Email = "student01@campusjob.vn",
            OtpChannel = "SMS"
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("0912345678", fakeSession.LastIdentifierForOtp);
        Assert.Equal(OtpPurpose.PhoneVerification, fakeSession.LastOtpPurpose);
        Assert.Equal("0912345678", fakeSms.LastPhoneNumber);
        Assert.Equal("654321", fakeSms.LastOtpCode);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task SendPhoneOtp_ForAuthenticatedUser_ShouldUpdateUnverifiedPhoneAndSendSmsOtp()
    {
        var user = new User
        {
            Id = "user-100",
            Email = "student100@campusjob.vn",
            PhoneNumber = null,
            AccountStatus = AccountStatus.Active
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = user };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService();
        var fakeSms = new FakeSmsSender();
        var fakeCurrentUser = new FakeCurrentUser("user-100");

        var handler = new SendPhoneOtpHandler(fakeRepo, fakeUow, fakeSession, fakeSms, fakeCurrentUser);
        var result = await handler.HandleAsync(new SendPhoneOtpCommand { PhoneNumber = "+84901888484" });

        Assert.True(result.IsSuccess);
        // PhoneNumber is persisted only upon VerifyPhoneOtp (never saved unverified)
        Assert.Null(user.PhoneNumber);
        Assert.Equal(0, fakeUow.SaveChangesCount);
        Assert.Equal("0901888484", fakeSession.LastIdentifierForOtp);
        Assert.Equal(OtpPurpose.PhoneVerification, fakeSession.LastOtpPurpose);
        Assert.Equal("0901888484", fakeSms.LastPhoneNumber);
        Assert.Equal("654321", fakeSms.LastOtpCode);
    }

    [Fact]
    public async Task SendPhoneOtp_ForAuthenticatedUser_ShouldThrowPhoneAlreadyExists_WhenPhoneBelongsToAnotherUser()
    {
        var user = new User
        {
            Id = "user-100",
            Email = "student100@campusjob.vn",
            AccountStatus = AccountStatus.Active
        };

        var fakeRepo = new FakeUserRepository
        {
            ExistingUser = user,
            PhoneExists = true
        };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService();
        var fakeSms = new FakeSmsSender();
        var fakeCurrentUser = new FakeCurrentUser("user-100");

        var handler = new SendPhoneOtpHandler(fakeRepo, fakeUow, fakeSession, fakeSms, fakeCurrentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendPhoneOtpCommand { PhoneNumber = "0901888484" }));

        Assert.Same(ErrorCode.PhoneAlreadyExists, ex.ErrorCode);
        Assert.Null(fakeSms.LastPhoneNumber);
    }

    [Fact]
    public async Task VerifyPhoneOtp_ShouldMarkPhoneVerified_AndActivatePendingAccount()
    {
        var pendingUser = new User
        {
            Id = "user-001",
            Username = "student01",
            Email = "student01@campusjob.vn",
            PhoneNumber = "0901888484",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = DateTime.UtcNow
        };

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = true };

        var handler = new VerifyPhoneOtpHandler(fakeRepo, fakeUow, fakeSession);
        var result = await handler.HandleAsync(new VerifyPhoneOtpCommand
        {
            PhoneNumber = "+84901888484",
            OtpCode = " 654321 "
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Active, pendingUser.AccountStatus);
        Assert.Equal(1, fakeUow.SaveChangesCount);
        Assert.Equal("0901888484", fakeSession.LastVerifiedIdentifier);
        Assert.Equal(OtpPurpose.PhoneVerification, fakeSession.LastVerifiedPurpose);
        Assert.Equal("654321", fakeSession.LastVerifiedOtpCode);
    }

    [Fact]
    public async Task VerifyPhoneOtp_ShouldThrowInvalidOrExpireOtp_WhenOtpIsInvalid()
    {
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeSession = new FakeAuthSessionService { OtpVerifyResult = false };

        var handler = new VerifyPhoneOtpHandler(fakeRepo, fakeUow, fakeSession);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new VerifyPhoneOtpCommand
            {
                PhoneNumber = "0901888484",
                OtpCode = "000000"
            }));

        Assert.Same(ErrorCode.InvalidOrExpireOtp, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    private sealed class FakeCurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId { get; } = userId;
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => !string.IsNullOrWhiteSpace(UserId);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? ExistingUser { get; set; }
        public User? AddedUser { get; private set; }
        public bool PhoneExists { get; set; }

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(PhoneExists);

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult<Role?>(new Role { Id = 1, Name = roleName });

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
        {
            AddedUser = user;
            return Task.CompletedTask;
        }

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
        public string HashPassword(string password) => $"HASHED_{password}";
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == $"HASHED_{password}";
    }

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public bool OtpVerifyResult { get; set; } = true;
        public string? LastIdentifierForOtp { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }
        public string? LastVerifiedIdentifier { get; private set; }
        public OtpPurpose? LastVerifiedPurpose { get; private set; }
        public string? LastVerifiedOtpCode { get; private set; }

        public Task<string> GenerateAndStoreOtpAsync(string identifier, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            LastIdentifierForOtp = identifier;
            LastOtpPurpose = purpose;
            return Task.FromResult("654321");
        }

        public Task<bool> VerifyAndConsumeOtpAsync(string identifier, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
        {
            LastVerifiedIdentifier = identifier;
            LastVerifiedPurpose = purpose;
            LastVerifiedOtpCode = otpCode;
            return Task.FromResult(OtpVerifyResult);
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
        public string? LastRecipient { get; private set; }

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            LastRecipient = to;
            return Task.CompletedTask;
        }

        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            LastRecipient = to;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSmsSender : ISmsSender
    {
        public string? LastPhoneNumber { get; private set; }
        public string? LastMessage { get; private set; }
        public string? LastOtpCode { get; private set; }
        public OtpPurpose? LastPurpose { get; private set; }

        public Task SendSmsAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
        {
            LastPhoneNumber = phoneNumber;
            LastMessage = message;
            return Task.CompletedTask;
        }

        public Task SendOtpSmsAsync(string phoneNumber, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            LastPhoneNumber = phoneNumber;
            LastOtpCode = otpCode;
            LastPurpose = purpose;
            return Task.CompletedTask;
        }
    }
}
