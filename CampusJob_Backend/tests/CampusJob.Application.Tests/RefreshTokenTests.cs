using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class RefreshTokenTests
{
    private static readonly DateTime FixedInitialExpiryUtc = DateTime.UtcNow.AddDays(5);

    private static AuthSessionData CreateValidSession() => new(
        SessionId: "sid-100",
        UserId: "user-100",
        RefreshTokenHash: "old-token-hash",
        ClientType: "WEB",
        AuthVersion: 2L,
        IssuedAtUtc: DateTime.UtcNow.AddDays(-2),
        ExpiresAtUtc: FixedInitialExpiryUtc,
        LastRotatedAtUtc: DateTime.UtcNow.AddMinutes(-15)
    );

    private static User CreateActiveUser() => new()
    {
        Id = "user-100",
        Username = "student100",
        Email = "student100@campusjob.vn",
        FullName = "Le Van C",
        AccountStatus = AccountStatus.Active,
        AvatarUrl = "https://cdn.campusjob.vn/avatar.png",
        RoleId = 1,
        Role = new Role { Id = 1, Name = "JOBSEEKER" }
    };

    [Fact]
    public async Task HandleAsync_ShouldRotateTokenAndReturnNewAuthTokens_WhenRefreshTokenIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeToken = new FakeTokenService { ParseSuccess = true, ParsedSessionId = "sid-100", ParsedHash = "old-token-hash" };
        var fakeSession = new FakeAuthSessionService
        {
            ExistingSession = CreateValidSession(),
            CurrentUserAuthVersion = 2L,
            RotateSuccess = true
        };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert: Trả về bộ token mới nhưng giữ nguyên thời hạn tuyệt đối 7 ngày ban đầu
        Assert.True(result.IsSuccess);
        Assert.Equal("new-jwt-access-token", result.Value.AccessToken);
        Assert.Equal("sid-100.new-secret", result.Value.RefreshToken);
        Assert.Equal(FixedInitialExpiryUtc, result.Value.RefreshTokenExpiresAtUtc);
        Assert.Equal("user-100", result.Value.User.Id);
        Assert.Equal("JOBSEEKER", result.Value.User.Role);

        // Assert: Đã xoay vòng (Rotate) hash trong Redis và KHÔNG thu hồi phiên
        Assert.Equal("sid-100", fakeSession.RotatedSessionId);
        Assert.Equal("old-token-hash", fakeSession.ExpectedOldHashPassed);
        Assert.Equal("new-token-hash", fakeSession.NewHashPassed);
        Assert.Null(fakeSession.RevokedSessionId);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowInvalidToken_WhenRefreshTokenFormatCannotBeParsed()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeToken = new FakeTokenService { ParseSuccess = false };
        var fakeSession = new FakeAuthSessionService();

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "malformed-token-without-dot" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidToken, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowTokenExpired_WhenSessionDoesNotExistInRedis()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeToken = new FakeTokenService { ParseSuccess = true };
        var fakeSession = new FakeAuthSessionService { ExistingSession = null };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.TokenExpired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowTokenExpired_WhenSessionHasExpired()
    {
        // Arrange
        var expiredSession = CreateValidSession() with { ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1) };
        var fakeRepo = new FakeUserRepository();
        var fakeToken = new FakeTokenService { ParseSuccess = true };
        var fakeSession = new FakeAuthSessionService { ExistingSession = expiredSession };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.TokenExpired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldRevokeSessionAndThrowTokenExpired_WhenAuthVersionDoesNotMatch()
    {
        // Arrange: Phiên cũ có AuthVersion = 2, nhưng User đã đổi mật khẩu / logout-all nên AuthVersion hiện tại = 3
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeToken = new FakeTokenService { ParseSuccess = true, ParsedSessionId = "sid-100" };
        var fakeSession = new FakeAuthSessionService
        {
            ExistingSession = CreateValidSession(), // AuthVersion = 2
            CurrentUserAuthVersion = 3L
        };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.TokenExpired, ex.ErrorCode);
        Assert.Equal("sid-100", fakeSession.RevokedSessionId);
        Assert.Equal("user-100", fakeSession.RevokedSessionUserId);
    }

    [Fact]
    public async Task HandleAsync_ShouldRevokeSessionAndThrowAccountBlockedOrInactive_WhenUserNotFoundInDatabase()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ExistingUser = null };
        var fakeToken = new FakeTokenService { ParseSuccess = true, ParsedSessionId = "sid-100" };
        var fakeSession = new FakeAuthSessionService
        {
            ExistingSession = CreateValidSession(),
            CurrentUserAuthVersion = 2L
        };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive, ex.ErrorCode);
        Assert.Equal("sid-100", fakeSession.RevokedSessionId);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task HandleAsync_ShouldRevokeSessionAndThrowAccountBlockedOrInactive_WhenUserIsNoLongerActive(AccountStatus status)
    {
        // Arrange
        var nonActiveUser = CreateActiveUser();
        nonActiveUser.AccountStatus = status;

        var fakeRepo = new FakeUserRepository { ExistingUser = nonActiveUser };
        var fakeToken = new FakeTokenService { ParseSuccess = true, ParsedSessionId = "sid-100" };
        var fakeSession = new FakeAuthSessionService
        {
            ExistingSession = CreateValidSession(),
            CurrentUserAuthVersion = 2L
        };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.old-secret" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive, ex.ErrorCode);
        Assert.Equal("sid-100", fakeSession.RevokedSessionId);
    }

    [Fact]
    public async Task HandleAsync_ShouldRevokeSessionAndThrowInvalidToken_WhenRefreshTokenReuseIsDetected()
    {
        // Arrange: RotateRefreshTokenAsync trả về false (Token cũ đã bị dùng trước đó -> phát hiện đánh cắp/dùng lại)
        var fakeRepo = new FakeUserRepository { ExistingUser = CreateActiveUser() };
        var fakeToken = new FakeTokenService { ParseSuccess = true, ParsedSessionId = "sid-100", ParsedHash = "reused-old-hash" };
        var fakeSession = new FakeAuthSessionService
        {
            ExistingSession = CreateValidSession() with { PreviousRefreshTokenHash = "reused-old-hash" },
            CurrentUserAuthVersion = 2L,
            RotateSuccess = false
        };

        var handler = new RefreshTokenHandler(fakeRepo, fakeToken, fakeSession);
        var command = new RefreshTokenCommand { RefreshToken = "sid-100.reused-old-secret" };

        // Act & Assert: Lập tức xóa phiên sid-100 để bảo vệ người dùng và ném InvalidToken (401)
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidToken, ex.ErrorCode);
        Assert.Equal("sid-100", fakeSession.RevokedSessionId);
        Assert.Equal("user-100", fakeSession.RevokedSessionUserId);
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

    private sealed class FakeTokenService : ITokenService
    {
        public bool ParseSuccess { get; set; } = true;
        public string ParsedSessionId { get; set; } = "sid-100";
        public string ParsedHash { get; set; } = "old-token-hash";

        public int AccessTokenExpirySeconds => 900;

        public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion) =>
            "new-jwt-access-token";

        public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null) =>
            new(
                SessionId: existingSessionId ?? "sid-100",
                RawToken: $"{existingSessionId ?? "sid-100"}.new-secret",
                HashedToken: "new-token-hash",
                ExpiresAtUtc: existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7));

        public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string hashedToken)
        {
            sessionId = ParsedSessionId;
            hashedToken = ParsedHash;
            return ParseSuccess;
        }
    }

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public AuthSessionData? ExistingSession { get; set; }
        public long CurrentUserAuthVersion { get; set; } = 2L;
        public bool RotateSuccess { get; set; } = true;

        public string? RotatedSessionId { get; private set; }
        public string? ExpectedOldHashPassed { get; private set; }
        public string? NewHashPassed { get; private set; }

        public string? RevokedSessionId { get; private set; }
        public string? RevokedSessionUserId { get; private set; }

        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingSession);

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CurrentUserAuthVersion);

        public Task<bool> RotateRefreshTokenAsync(
            string sessionId,
            string expectedOldHash,
            string newHash,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
        {
            RotatedSessionId = sessionId;
            ExpectedOldHashPassed = expectedOldHash;
            NewHashPassed = newHash;
            return Task.FromResult(RotateSuccess);
        }

        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            RevokedSessionId = sessionId;
            RevokedSessionUserId = userId;
            return Task.CompletedTask;
        }

        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CurrentUserAuthVersion + 1);

        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default) =>
            Task.FromResult("123456");

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
