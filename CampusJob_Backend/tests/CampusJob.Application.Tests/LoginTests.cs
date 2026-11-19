using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Application.Abstractions.Common;

namespace CampusJob.Application.Tests;

public class LoginTests
{
    private sealed class RecordingAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = new();
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default) { Logs.Add(log); return Task.CompletedTask; }
    }

    [Fact]
    public async Task FailedLoginAudit_UsesKnownDatabaseIdentityAndMarksTheExceptionToAvoidDuplicateLogs()
    {
        var audit = new RecordingAudit(); var user = CreateActiveUser();
        var handler = new LoginHandler(new FakeUserRepository { ExistingUser = user }, new FakePasswordHasher(), new FakeTokenService(), new FakeAuthSessionService(), audit);
        var exception = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new LoginCommand { Email = user.Email, Password = "private-wrong-password" }));
        var log = Assert.Single(audit.Logs);
        Assert.Equal(user.Id, log.ActorUserId); Assert.Equal("LOGIN_FAILED", log.EventType); Assert.Equal(401, log.StatusCode);
        Assert.DoesNotContain("private-wrong-password", log.DetailsJson);
        Assert.Equal(true, exception.Data["SystemAudit.Recorded"]);
    }

    private static User CreateActiveUser() => new()
    {
        Id = "user-100",
        Username = "student100",
        Email = "student100@campusjob.vn",
        PasswordHash = "HASHED_Password@123",
        FullName = "Le Van C",
        AccountStatus = AccountStatus.Active,
        AvatarUrl = "https://cdn.campusjob.vn/avatar.png",
        RoleId = 1,
        Role = new Role { Id = 1, Name = "JOBSEEKER" }
    };

    // =========================================================================
    // PHẦN 1: UNIT TEST CHO INPUT VALIDATION (AuthValidationRules.ValidateLogin)
    // =========================================================================

    [Fact]
    public void ValidateLogin_ShouldPass_WhenEmailAndPasswordAreProvided()
    {
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = "Password@123",
            ClientType = "WEB"
        };

        var exception = Record.Exception(() => AuthValidationRules.ValidateLogin(command));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateLogin_ShouldThrowValidationException_WhenEmailIsEmpty(string emptyEmail)
    {
        var command = new LoginCommand
        {
            Email = emptyEmail,
            Password = "Password@123"
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateLogin(command));

        Assert.True(ex.Errors.ContainsKey(nameof(LoginCommand.Email)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateLogin_ShouldThrowValidationException_WhenPasswordIsEmpty(string emptyPassword)
    {
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = emptyPassword
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateLogin(command));

        Assert.True(ex.Errors.ContainsKey(nameof(LoginCommand.Password)));
    }

    [Fact]
    public void ValidateLogin_ShouldCollectBothErrors_WhenEmailAndPasswordAreEmpty()
    {
        var command = new LoginCommand
        {
            Email = "",
            Password = ""
        };

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateLogin(command));

        Assert.True(ex.Errors.ContainsKey(nameof(LoginCommand.Email)));
        Assert.True(ex.Errors.ContainsKey(nameof(LoginCommand.Password)));
    }

    // =========================================================================
    // PHẦN 2: UNIT TEST CHO BUSINESS LOGIC & SECURITY (LoginHandler.HandleAsync)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnTokens_WhenLoginWithUsername()
    {
        // Arrange
        var activeUser = CreateActiveUser();
        var fakeRepo = new FakeUserRepository { ExistingUser = activeUser };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService { AuthVersionToReturn = 3L };

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            UsernameOrEmail = "student100",
            Password = "Password@123",
            ClientType = "WEB"
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("fake-jwt-access-token", result.Value.AccessToken);
        Assert.Equal("student100@campusjob.vn", fakeSessionService.ClearedFailedLoginEmail);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("MANAGER")]
    [InlineData("STAFF")]
    public async Task HandleAsync_ShouldRejectDisallowedRolesWith403_WhenClientTypeIsMobile(string roleName)
    {
        var user = CreateActiveUser();
        user.Role = new Role { Id = 99, Name = roleName };
        var audit = new RecordingAudit();
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LoginHandler(
            new FakeUserRepository { ExistingUser = user },
            new FakePasswordHasher(),
            new FakeTokenService(),
            fakeSessionService,
            audit);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new LoginCommand
        {
            Email = user.Email,
            Password = "Password@123",
            ClientType = "MOBILE"
        }));

        Assert.Equal(ErrorCode.MobileRoleNotAllowed, ex.ErrorCode);
        Assert.Null(fakeSessionService.CreatedSession);
        var log = Assert.Single(audit.Logs);
        Assert.Equal(403, log.StatusCode);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("MANAGER")]
    public async Task HandleAsync_ShouldAllowAdminAndManager_WhenClientTypeIsWeb(string roleName)
    {
        var user = CreateActiveUser();
        user.Role = new Role { Id = 99, Name = roleName };
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LoginHandler(
            new FakeUserRepository { ExistingUser = user },
            new FakePasswordHasher(),
            new FakeTokenService(),
            fakeSessionService);

        var result = await handler.HandleAsync(new LoginCommand
        {
            Email = user.Email,
            Password = "Password@123",
            ClientType = "WEB"
        });

        Assert.True(result.IsSuccess);
        Assert.Equal("WEB", fakeSessionService.CreatedSession?.ClientType);
    }



    [Theory]
    [InlineData("WEB", "WEB")]
    [InlineData("mobile", "MOBILE")]
    [InlineData("", "WEB")]
    public async Task HandleAsync_ShouldReturnTokensAndCreateSession_WhenCredentialsAreValid(
        string inputClientType,
        string expectedSavedClientType)
    {
        // Arrange
        var activeUser = CreateActiveUser();
        var fakeRepo = new FakeUserRepository { ExistingUser = activeUser };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService { AuthVersionToReturn = 3L };

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "  Student100@CampusJob.VN  ",
            Password = "Password@123",
            ClientType = inputClientType
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert: Kết quả trả về
        Assert.True(result.IsSuccess);
        Assert.Equal("fake-jwt-access-token", result.Value.AccessToken);
        Assert.Equal("sid-001.secret-xyz", result.Value.RefreshToken);
        Assert.Equal(900, result.Value.ExpiresInSeconds);
        Assert.Equal("user-100", result.Value.User.Id);
        Assert.Equal("JOBSEEKER", result.Value.User.Role);
        Assert.Equal("ACTIVE", result.Value.User.AccountStatus);

        // Assert: Đã xóa bộ đếm đăng nhập sai và lưu phiên mới vào Redis
        Assert.Equal("student100@campusjob.vn", fakeSessionService.ClearedFailedLoginEmail);
        Assert.NotNull(fakeSessionService.CreatedSession);
        Assert.Equal("sid-001", fakeSessionService.CreatedSession!.SessionId);
        Assert.Equal("user-100", fakeSessionService.CreatedSession.UserId);
        Assert.Equal("hashed-refresh-token", fakeSessionService.CreatedSession.RefreshTokenHash);
        Assert.Equal(expectedSavedClientType, fakeSessionService.CreatedSession.ClientType);
        Assert.Equal(3L, fakeSessionService.CreatedSession.AuthVersion);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowLoginRateLimitExceeded_WhenBruteForceLimitReached()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService { LoginAllowed = false };

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = "Password@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.LoginRateLimitExceeded, ex.ErrorCode);
        Assert.Null(fakeSessionService.CreatedSession);
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordFailedAttemptAndThrowInvalidCredentials_WhenUserDoesNotExist()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService();

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "  NotFound@CampusJob.VN ",
            Password = "Password@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidCredentials, ex.ErrorCode);
        Assert.Equal("notfound@campusjob.vn", fakeSessionService.RecordedFailedLoginEmail);
        Assert.Null(fakeSessionService.CreatedSession);
    }

    [Fact]
    public async Task HandleAsync_ShouldRecordFailedAttemptAndThrowInvalidCredentials_WhenPasswordIsIncorrect()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService();

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = "WrongPassword@999"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidCredentials, ex.ErrorCode);
        Assert.Equal("student100@campusjob.vn", fakeSessionService.RecordedFailedLoginEmail);
        Assert.Null(fakeSessionService.CreatedSession);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAccountNotVerified_WhenAccountStatusIsPendingVerification()
    {
        // Arrange
        var pendingUser = CreateActiveUser();
        pendingUser.AccountStatus = AccountStatus.PendingVerification;

        var fakeRepo = new FakeUserRepository { ExistingUser = pendingUser };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService();

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = "Password@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountNotVerified, ex.ErrorCode);
        Assert.Null(fakeSessionService.CreatedSession);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task HandleAsync_ShouldThrowAccountBlockedOrInactive_WhenAccountIsNotActive(AccountStatus status)
    {
        // Arrange
        var nonActiveUser = CreateActiveUser();
        nonActiveUser.AccountStatus = status;

        var fakeRepo = new FakeUserRepository { ExistingUser = nonActiveUser };
        var fakeHasher = new FakePasswordHasher();
        var fakeTokenService = new FakeTokenService();
        var fakeSessionService = new FakeAuthSessionService();

        var handler = new LoginHandler(fakeRepo, fakeHasher, fakeTokenService, fakeSessionService);
        var command = new LoginCommand
        {
            Email = "student100@campusjob.vn",
            Password = "Password@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive, ex.ErrorCode);
        Assert.Null(fakeSessionService.CreatedSession);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GoogleOnlyAccountCannotSignInWithPassword(string? passwordHash)
    {
        var user = CreateActiveUser();
        user.GoogleSubject = "google-user-100";
        user.PasswordHash = passwordHash;
        var hasher = new FakePasswordHasher();
        var sessions = new FakeAuthSessionService();
        var handler = new LoginHandler(
            new FakeUserRepository { ExistingUser = user }, hasher, new FakeTokenService(), sessions);

        var exception = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new LoginCommand
        {
            Email = user.Email,
            Password = "Password@123"
        }));

        Assert.Same(ErrorCode.InvalidCredentials, exception.ErrorCode);
        Assert.Equal(0, hasher.VerifyCalls);
        Assert.Equal(user.Email, sessions.RecordedFailedLoginEmail);
        Assert.Null(sessions.ClearedFailedLoginEmail);
        Assert.Null(sessions.CreatedSession);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? ExistingUser { get; set; }

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUser);

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default)
        {
            if (ExistingUser != null && string.Equals(ExistingUser.Username, username.Trim(), StringComparison.OrdinalIgnoreCase))
                return Task.FromResult<User?>(ExistingUser);
            return Task.FromResult<User?>(null);
        }

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default)
        {
            if (ExistingUser == null) return Task.FromResult<User?>(null);
            var trimmed = identifier.Trim();
            if (string.Equals(ExistingUser.Email, trimmed, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ExistingUser.Username, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<User?>(ExistingUser);
            }
            return Task.FromResult<User?>(null);
        }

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

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public bool LoginAllowed { get; set; } = true;
        public long AuthVersionToReturn { get; set; } = 1L;

        public string? RecordedFailedLoginEmail { get; private set; }
        public string? ClearedFailedLoginEmail { get; private set; }
        public AuthSessionData? CreatedSession { get; private set; }

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(LoginAllowed);

        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default)
        {
            RecordedFailedLoginEmail = email;
            return Task.CompletedTask;
        }

        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default)
        {
            ClearedFailedLoginEmail = email;
            return Task.CompletedTask;
        }

        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
        {
            CreatedSession = session;
            return Task.CompletedTask;
        }

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AuthVersionToReturn);

        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AuthVersionToReturn + 1);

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

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default) =>
            Task.FromResult("123456");

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
