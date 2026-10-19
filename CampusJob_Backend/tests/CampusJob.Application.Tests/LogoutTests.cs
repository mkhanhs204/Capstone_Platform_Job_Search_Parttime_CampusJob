using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.Commands.Logout;

namespace CampusJob.Application.Tests;

public class LogoutTests
{
    [Fact]
    public async Task HandleAsync_ShouldRevokeSingleSession_WhenLogoutAllDevicesIsFalseAndSessionIdIsProvided()
    {
        // Arrange
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LogoutHandler(fakeSessionService);
        var command = new LogoutCommand
        {
            UserId = "user-100",
            SessionId = "sid-abc",
            LogoutAllDevices = false
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Logged out successfully.", result.Value);
        Assert.Equal("sid-abc", fakeSessionService.RevokedSessionId);
        Assert.Equal("user-100", fakeSessionService.RevokedSessionUserId);
        Assert.Null(fakeSessionService.RevokedAllSessionsUserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldReturnSuccessWithoutCallingRevoke_WhenLogoutAllDevicesIsFalseAndSessionIdIsMissing(string? emptySessionId)
    {
        // Arrange
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LogoutHandler(fakeSessionService);
        var command = new LogoutCommand
        {
            UserId = "user-100",
            SessionId = emptySessionId,
            LogoutAllDevices = false
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Logged out successfully.", result.Value);
        Assert.Null(fakeSessionService.RevokedSessionId);
        Assert.Null(fakeSessionService.RevokedAllSessionsUserId);
    }

    [Fact]
    public async Task HandleAsync_ShouldRevokeAllUserSessions_WhenLogoutAllDevicesIsTrue()
    {
        // Arrange
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LogoutHandler(fakeSessionService);
        var command = new LogoutCommand
        {
            UserId = "user-100",
            SessionId = "sid-abc",
            LogoutAllDevices = true
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Logged out from all devices successfully.", result.Value);
        Assert.Equal("user-100", fakeSessionService.RevokedAllSessionsUserId);
        Assert.Null(fakeSessionService.RevokedSessionId); // Không gọi xóa lẻ khi đã xóa toàn bộ
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAuthenticationRequired_WhenUserIdIsEmpty(string emptyUserId)
    {
        // Arrange
        var fakeSessionService = new FakeAuthSessionService();
        var handler = new LogoutHandler(fakeSessionService);
        var command = new LogoutCommand
        {
            UserId = emptyUserId,
            SessionId = "sid-abc",
            LogoutAllDevices = false
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
        Assert.Null(fakeSessionService.RevokedSessionId);
        Assert.Null(fakeSessionService.RevokedAllSessionsUserId);
    }

    // =========================================================================
    // TEST DOUBLE (FAKE)
    // =========================================================================

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public string? RevokedSessionId { get; private set; }
        public string? RevokedSessionUserId { get; private set; }
        public string? RevokedAllSessionsUserId { get; private set; }

        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            RevokedSessionId = sessionId;
            RevokedSessionUserId = userId;
            return Task.CompletedTask;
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
