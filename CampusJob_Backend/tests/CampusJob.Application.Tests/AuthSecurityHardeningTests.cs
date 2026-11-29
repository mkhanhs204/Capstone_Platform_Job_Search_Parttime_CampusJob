using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.GoogleLogin;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class AuthSecurityHardeningTests
{
    // =========================================================================
    // UTC114 / TC-SEC-013 / TC-SEC-036: Block PendingVerification privilege escalation & takeover
    // =========================================================================

    [Theory]
    [InlineData("MANAGER", 3)]
    [InlineData("ADMIN", 4)]
    public async Task Register_ShouldRejectTakeover_WhenPendingUsernameBelongsToPrivilegedRole(string roleName, int roleId)
    {
        var privilegedPendingUser = new User
        {
            Id = "priv-1",
            Username = "mgr_pending",
            Email = "manager@campusjob.vn",
            PasswordHash = "HASHED_Original@1",
            FullName = "Original Manager",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            RoleId = roleId,
            Role = new Role { Id = roleId, Name = roleName }
        };

        var repo = new StubUserRepo { ByUsername = privilegedPendingUser };
        var uow = new StubUow();
        var hasher = new StubHasher();
        var sessions = new StubSessionService();
        var email = new StubEmailSender();

        var handler = new RegisterHandler(repo, uow, hasher, sessions, email);
        var cmd = new RegisterCommand
        {
            FullName = "Attacker",
            Username = "mgr_pending",
            Email = "attacker@evil.com",
            PhoneNumber = "0912345678",
            AccountType = "JOBSEEKER",
            Password = "Attacker@123",
            ConfirmPassword = "Attacker@123",
            AgreeTerms = true
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(cmd));
        Assert.Equal(ErrorCode.UsernameAlreadyExists, ex.ErrorCode);
        Assert.Equal("manager@campusjob.vn", privilegedPendingUser.Email);
        Assert.Equal("HASHED_Original@1", privilegedPendingUser.PasswordHash);
        Assert.Equal(0, uow.SaveCount);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "google-subject")]
    public async Task Register_ShouldProtectPreviouslyVerifiedOrGooglePendingAccounts(bool verified, string? googleSubject)
    {
        var previouslyVerifiedUser = new User
        {
            Id = "user-prev-verified",
            Username = "student_verified",
            Email = "old@campusjob.vn",
            PasswordHash = "HASHED_Original@1",
            FullName = "Verified Student",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = verified ? DateTime.UtcNow.AddDays(-10) : null,
            GoogleSubject = googleSubject,
            RoleId = 1,
            Role = new Role { Id = 1, Name = "JOBSEEKER" }
        };

        var repo = new StubUserRepo { ByUsername = previouslyVerifiedUser };
        var uow = new StubUow();
        var handler = new RegisterHandler(repo, uow, new StubHasher(), new StubSessionService(), new StubEmailSender());

        var cmd = new RegisterCommand
        {
            FullName = "Attacker",
            Username = "student_verified",
            Email = "attacker@evil.com",
            PhoneNumber = "0912345678",
            AccountType = "JOBSEEKER",
            Password = "Attacker@123",
            ConfirmPassword = "Attacker@123",
            AgreeTerms = true
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(cmd));
        Assert.Equal(ErrorCode.UsernameAlreadyExists, ex.ErrorCode);
        Assert.Equal("old@campusjob.vn", previouslyVerifiedUser.Email);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Register_ShouldRejectTakeover_WhenPendingUserRoleDiffersFromAccountType()
    {
        var pendingRecruiter = new User
        {
            Id = "rec-pending",
            Username = "recruiter_pending",
            Email = "rec@company.vn",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null,
            RoleId = 2,
            Role = new Role { Id = 2, Name = "RECRUITER" }
        };

        var repo = new StubUserRepo { ByUsername = pendingRecruiter };
        var uow = new StubUow();
        var handler = new RegisterHandler(repo, uow, new StubHasher(), new StubSessionService(), new StubEmailSender());

        var cmd = new RegisterCommand
        {
            FullName = "Attacker",
            Username = "recruiter_pending",
            Email = "attacker@evil.com",
            PhoneNumber = "0912345678",
            AccountType = "JOBSEEKER",
            Password = "Attacker@123",
            ConfirmPassword = "Attacker@123",
            AgreeTerms = true
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(cmd));
        Assert.Equal(ErrorCode.UsernameAlreadyExists, ex.ErrorCode);
        Assert.Equal(0, uow.SaveCount);
    }

    // =========================================================================
    // UTC118 / TC-SEC-017 / TC-SEC-043: SendPhoneOtp & VerifyPhoneOtp hardening
    // =========================================================================

    [Fact]
    public async Task SendPhoneOtp_ShouldNotOverwriteUnverifiedPhoneInDatabaseBeforeVerification()
    {
        var user = new User
        {
            Id = "user-1",
            PhoneNumber = "0900000001",
            AccountStatus = AccountStatus.Active
        };
        var repo = new StubUserRepo { ById = user };
        var uow = new StubUow();
        var sessions = new StubSessionService();
        var sms = new StubSmsSender();
        var current = new StubCurrentUser("user-1");

        var handler = new SendPhoneOtpHandler(repo, uow, sessions, sms, current);
        var result = await handler.HandleAsync(new SendPhoneOtpCommand { PhoneNumber = "0912 345 678" });

        Assert.True(result.IsSuccess);
        Assert.Equal("0900000001", user.PhoneNumber); // Unchanged until OTP verified!
        Assert.Equal(0, uow.SaveCount);
        Assert.Equal("0912345678", sms.LastPhone);
    }

    [Fact]
    public async Task VerifyPhoneOtp_ShouldNotActivatePendingUserWithUnverifiedEmail()
    {
        var user = new User
        {
            Id = "user-pending",
            PhoneNumber = "0912345678",
            AccountStatus = AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = null
        };
        var repo = new StubUserRepo { ById = user, ByPhone = user };
        var uow = new StubUow();
        var sessions = new StubSessionService { OtpValid = true };
        var handler = new VerifyPhoneOtpHandler(repo, uow, sessions, new StubCurrentUser("user-pending"));

        var result = await handler.HandleAsync(new VerifyPhoneOtpCommand
        {
            PhoneNumber = "0912 345 678",
            OtpCode = "123456"
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.PendingVerification, user.AccountStatus); // Email OTP not bypassed!
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task VerifyPhoneOtp_ShouldRejectRestrictedAccount(AccountStatus status)
    {
        var user = new User
        {
            Id = "user-blocked",
            PhoneNumber = "0912345678",
            AccountStatus = status
        };
        var repo = new StubUserRepo { ById = user, ByPhone = user };
        var uow = new StubUow();
        var sessions = new StubSessionService { OtpValid = true };
        var handler = new VerifyPhoneOtpHandler(repo, uow, sessions, new StubCurrentUser("user-blocked"));

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new VerifyPhoneOtpCommand
        {
            PhoneNumber = "0912345678",
            OtpCode = "123456"
        }));

        Assert.Equal(ErrorCode.AccountBlockedOrInactive, ex.ErrorCode);
        Assert.Equal(0, uow.SaveCount);
    }

    // =========================================================================
    // UTC119 & UTC120: Phone spaces, trimmed username/charset, max company & password
    // =========================================================================

    [Theory]
    [InlineData("0912 345 678")]
    [InlineData(" +84 912 345 678 ")]
    public void ValidatePhone_ShouldAcceptPhoneWithSpaces(string phone)
    {
        Assert.True(AuthValidationRules.IsValidPhone(phone));
        Assert.Equal("0912345678", AuthValidationRules.NormalizeVietnamPhone(phone));
    }

    [Theory]
    [InlineData("  a  ")]
    [InlineData("user@domain")]
    [InlineData("user name")]
    public void ValidateRegister_ShouldRejectInvalidTrimmedUsernameOrCharset(string badUsername)
    {
        var cmd = new RegisterCommand
        {
            FullName = "Nguyen Van A",
            Username = badUsername,
            Email = "valid@campusjob.vn",
            AccountType = "JOBSEEKER",
            Password = "Password@123",
            ConfirmPassword = "Password@123",
            AgreeTerms = true
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(cmd));
        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Username)));
    }

    [Fact]
    public void ValidateRegister_ShouldRejectCompanyNameOver255AndPasswordOver128()
    {
        var longPassword = new string('a', 127) + "1@"; // 129 chars
        var cmd = new RegisterCommand
        {
            FullName = "Tran Thi B",
            Username = "tranthib",
            Email = "hr@campus.vn",
            AccountType = "RECRUITER",
            CompanyName = new string('C', 256),
            Password = longPassword,
            ConfirmPassword = longPassword,
            AgreeTerms = true
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(cmd));
        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.CompanyName)));
        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Password)));
    }

    // =========================================================================
    // UTC121: Google auto-generated username <= 30 chars (Admin-update compatible)
    // =========================================================================

    [Fact]
    public async Task CompleteGoogleLogin_ShouldGenerateUsernameWithinMaxLength30_ForNativeClients()
    {
        var ticketStore = new StubGoogleTicketStore();
        var googleRepo = new StubGoogleAccountRepo();
        var userRepo = new StubUserRepo();
        var uow = new StubUow();
        var handler = new CompleteGoogleLoginHandler(
            ticketStore,
            googleRepo,
            userRepo,
            uow,
            new StubHasher(),
            new StubTokenService(),
            new StubSessionService(),
            new StubEmailSender());

        var res = await handler.HandleAsync(
            new CompleteGoogleLoginCommand("ticket-1", "Nguyen Google", true, ClientType: "MOBILE", PhoneNumber: "0912345678"),
            browserToken: "browser-1");

        Assert.Equal("AUTHENTICATED", res.Status);
        Assert.NotNull(userRepo.AddedUser);
        Assert.InRange(userRepo.AddedUser!.Username.Length, AuthValidationRules.MinUsernameLength, AuthValidationRules.MaxUsernameLength);
        Assert.Matches(@"^[a-zA-Z0-9_.-]+$", userRepo.AddedUser.Username);
    }

    // =========================================================================
    // UTC122 / TC-SEC-016 / TC-SEC-041 / TC-SEC-042:
    // RefreshToken bogus-secret no-DoS & no status oracle; ChangePassword & ResetPassword guards
    // =========================================================================

    [Fact]
    public async Task RefreshToken_ShouldNotRevokeSessionOrLeakBlockedStatus_WhenSecretIsBogus()
    {
        var blockedUser = new User
        {
            Id = "user-blocked",
            AccountStatus = AccountStatus.Blocked,
            Role = new Role { Id = 1, Name = "JOBSEEKER" }
        };
        var repo = new StubUserRepo { ById = blockedUser };
        var tokens = new StubTokenService { ParsedSessionId = "sid-live", ParsedHash = "totally-bogus-hash" };
        var sessions = new StubSessionService
        {
            Session = new AuthSessionData(
                SessionId: "sid-live",
                UserId: "user-blocked",
                RefreshTokenHash: "real-active-hash",
                ClientType: "WEB",
                AuthVersion: 1L,
                IssuedAtUtc: DateTime.UtcNow.AddMinutes(-10),
                ExpiresAtUtc: DateTime.UtcNow.AddDays(5),
                LastRotatedAtUtc: DateTime.UtcNow.AddMinutes(-5),
                PreviousRefreshTokenHash: "previously-rotated-hash")
        };

        var handler = new RefreshTokenHandler(repo, tokens, sessions);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new RefreshTokenCommand { RefreshToken = "sid-live.bogus" }));

        Assert.Equal(ErrorCode.InvalidToken, ex.ErrorCode); // Uniform 401, NOT 403 oracle!
        Assert.Null(sessions.RevokedSessionId);             // Active session NOT DoS-revoked!
        Assert.Equal(0, repo.GetByIdCalls);                 // DB NOT queried before hash check!
    }

    [Fact]
    public async Task ChangePassword_ShouldRejectBlockedUser_AndRateLimitFailedCurrentPassword()
    {
        var blocked = new User
        {
            Id = "u-blocked",
            PasswordHash = "HASHED_OldPass@123",
            AccountStatus = AccountStatus.Blocked,
            Role = new Role { Id = 1, Name = "JOBSEEKER" }
        };
        var handlerBlocked = new ChangePasswordHandler(
            new StubUserRepo { ById = blocked },
            new StubUow(),
            new StubHasher(),
            new StubSessionService());

        var exBlocked = await Assert.ThrowsAsync<AppException>(() => handlerBlocked.HandleAsync(new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@456",
            ConfirmNewPassword = "NewPass@456"
        }, currentUserId: "u-blocked"));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive, exBlocked.ErrorCode);

        var active = new User
        {
            Id = "u-active",
            PasswordHash = "HASHED_OldPass@123",
            AccountStatus = AccountStatus.Active,
            Role = new Role { Id = 1, Name = "JOBSEEKER" }
        };
        var sessions = new StubSessionService { LoginAllowed = false };
        var handlerRateLimited = new ChangePasswordHandler(
            new StubUserRepo { ById = active },
            new StubUow(),
            new StubHasher(),
            sessions);

        var exRate = await Assert.ThrowsAsync<AppException>(() => handlerRateLimited.HandleAsync(new ChangePasswordCommand
        {
            CurrentPassword = "WrongPass@123",
            NewPassword = "NewPass@456",
            ConfirmNewPassword = "NewPass@456"
        }, currentUserId: "u-active"));
        Assert.Equal(ErrorCode.LoginRateLimitExceeded, exRate.ErrorCode);
    }

    [Fact]
    public async Task ResetPassword_ShouldRejectBlockedUser()
    {
        var blocked = new User
        {
            Id = "u-blocked",
            Email = "blocked@campusjob.vn",
            AccountStatus = AccountStatus.Blocked
        };
        var repo = new StubUserRepo { ByEmail = blocked };
        var uow = new StubUow();
        var sessions = new StubSessionService { OtpValid = true };
        var handler = new ResetPasswordHandler(repo, uow, new StubHasher(), sessions);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new ResetPasswordCommand
        {
            Email = "blocked@campusjob.vn",
            OtpCode = "123456",
            NewPassword = "NewPassword@2026",
            ConfirmNewPassword = "NewPassword@2026"
        }));

        Assert.Equal(ErrorCode.AccountBlockedOrInactive, ex.ErrorCode);
        Assert.Equal(0, uow.SaveCount);
    }

    // =========================================================================
    // Test Doubles
    // =========================================================================
    private sealed class StubCurrentUser(string id) : ICurrentUser
    {
        public string? UserId => id;
        public string? Email => null;
        public string? Role => "JOBSEEKER";
        public string? SessionId => "sid-1";
        public bool IsAuthenticated => true;
    }

    private sealed class StubUow : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken ct = default) { SaveCount++; return Task.FromResult(1); }
        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task BeginReadCommittedTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"HASHED_{password}";
        public bool VerifyPassword(string password, string hash) => hash == $"HASHED_{password}";
    }

    private sealed class StubEmailSender : IEmailSender
    {
        public Task SendOtpEmailAsync(string toEmail, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken ct = default) => Task.CompletedTask;
        public Task SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubSmsSender : ISmsSender
    {
        public string? LastPhone { get; private set; }
        public Task SendOtpSmsAsync(string toPhoneNumber, string otpCode, OtpPurpose purpose, CancellationToken ct = default)
        {
            LastPhone = toPhoneNumber;
            return Task.CompletedTask;
        }
        public Task SendSmsAsync(string toPhoneNumber, string message, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubUserRepo : IUserRepository
    {
        public User? ById { get; set; }
        public User? ByEmail { get; set; }
        public User? ByUsername { get; set; }
        public User? ByPhone { get; set; }
        public User? AddedUser { get; private set; }
        public int GetByIdCalls { get; private set; }

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken ct = default) { GetByIdCalls++; return Task.FromResult(ById); }
        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken ct = default) => Task.FromResult(ByEmail);
        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken ct = default) => Task.FromResult(ByUsername);
        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken ct = default) => Task.FromResult(ByEmail ?? ByUsername);
        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken ct = default) => Task.FromResult(ByPhone);
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken ct = default) => Task.FromResult(false);
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken ct = default) =>
            Task.FromResult<Role?>(roleName switch
            {
                "JOBSEEKER" => new Role { Id = 1, Name = "JOBSEEKER" },
                "RECRUITER" => new Role { Id = 2, Name = "RECRUITER" },
                "MANAGER" => new Role { Id = 3, Name = "MANAGER" },
                "ADMIN" => new Role { Id = 4, Name = "ADMIN" },
                _ => null
            });
        public Task AddUserAsync(User user, CancellationToken ct = default) { AddedUser = user; return Task.CompletedTask; }
        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubSessionService : IAuthSessionService
    {
        public AuthSessionData? Session { get; set; }
        public bool OtpValid { get; set; } = true;
        public bool LoginAllowed { get; set; } = true;
        public string? RevokedSessionId { get; private set; }

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken ct = default) => Task.FromResult(1L);
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken ct = default) => Task.FromResult(2L);
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken ct = default) => Task.FromResult(Session);
        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken ct = default) => Task.FromResult(true);
        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken ct = default) { RevokedSessionId = sessionId; return Task.CompletedTask; }
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken ct = default) => Task.FromResult("123456");
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken ct = default) => Task.FromResult(OtpValid);
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken ct = default) => Task.FromResult(LoginAllowed);
        public Task RecordFailedLoginAsync(string email, CancellationToken ct = default) => Task.CompletedTask;
        public Task ClearFailedLoginAsync(string email, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubTokenService : ITokenService
    {
        public string ParsedSessionId { get; set; } = "sid-1";
        public string ParsedHash { get; set; } = "hash-1";
        public int AccessTokenExpirySeconds => 900;
        public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion) => "jwt-token";
        public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null) =>
            new(existingSessionId ?? "sid-1", "sid-1.secret", "new-hash", existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7));
        public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string hashedToken)
        {
            sessionId = ParsedSessionId;
            hashedToken = ParsedHash;
            return true;
        }
    }

    private sealed class StubGoogleTicketStore : IGoogleSignInTicketStore
    {
        private readonly GoogleSignInTicket _ticket = new(
            Identity: new GoogleIdentity("sub-google-01", "newgoogle@gmail.com", true, null, "Nguyen Google", null, null),
            Purpose: "REGISTER_REQUIRED",
            UserId: null,
            ExpiresAtUtc: DateTime.UtcNow.AddMinutes(5),
            IsMobileFirebase: true);

        public Task<string> CreateAsync(GoogleSignInTicket ticket, string browserToken, CancellationToken ct = default) => Task.FromResult("ticket-1");
        public Task<GoogleSignInTicket?> ReadAsync(string ticket, string? browserToken, CancellationToken ct = default) => Task.FromResult<GoogleSignInTicket?>(_ticket);
        public Task<bool> ConsumeAsync(string ticket, string? browserToken, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class StubGoogleAccountRepo : IGoogleAccountRepository
    {
        public Task<User?> GetBySubjectWithRoleAsync(string subject, CancellationToken ct = default) => Task.FromResult<User?>(null);
        public Task<bool> TryLinkAsync(string userId, string subject, CancellationToken ct = default) => Task.FromResult(true);
    }
}
