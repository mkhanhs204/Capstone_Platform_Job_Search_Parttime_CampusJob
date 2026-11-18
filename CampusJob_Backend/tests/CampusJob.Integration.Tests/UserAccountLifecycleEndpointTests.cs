using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Integration.Tests;

public sealed class UserAccountLifecycleEndpointTests : IAsyncLifetime
{
    private const string SigningKey = "UserLifecycle_HttpTests_SigningKey_NotARealSecret_123456";
    private readonly InMemoryStore _store = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ITokenService _tokenService = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = SigningKey,
            ["Jwt:Issuer"] = "user-lifecycle-tests",
            ["Jwt:Audience"] = "user-lifecycle-tests"
        });

        builder.Services.AddControllers().AddApplicationPart(typeof(UsersController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddSingleton<ITokenService, TokenService>();
        builder.Services.AddSingleton<IUserRepository>(_store);
        builder.Services.AddSingleton<IUserAccountRepository>(_store);
        builder.Services.AddSingleton<IUnitOfWork>(_store);
        builder.Services.AddSingleton<IPasswordHasher>(_store);
        builder.Services.AddSingleton<IAuthSessionService>(_store);
        builder.Services.AddSingleton<IEmailSender>(_store);
        builder.Services.AddSingleton<ISmsSender>(_store);

        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        _tokenService = _app.Services.GetRequiredService<ITokenService>();
        _client = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            BaseAddress = new Uri(_app.Urls.Single())
        };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task AdminCreatedUser_StartsPendingVerification_VerifiesOtp_AndEmailChangeRevokesSessions()
    {
        var admin = _store.AddActiveUser("admin-1", "sysadmin", "admin@campusjob.vn", "ADMIN");
        var adminSessionId = "admin-session-1";
        var adminVersion = await _store.GetOrCreateUserAuthVersionAsync(admin.Id);
        await _store.CreateSessionAsync(new AuthSessionData(
            adminSessionId, admin.Id, "hash-admin", "WEB", adminVersion, DateTime.UtcNow, DateTime.UtcNow.AddDays(7), DateTime.UtcNow));
        var adminToken = _tokenService.GenerateAccessToken(admin, "ADMIN", adminSessionId, adminVersion);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Post, "/api/users")
        {
            Content = JsonContent.Create(new
            {
                username = "manager_new",
                email = "  MANAGER.NEW@CampusJob.vn  ",
                fullName = "Quản lý mới",
                password = "Password123!",
                role = "MANAGER"
            })
        };
        adminRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        using var createResponse = await _client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createdPayload = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var createdId = createdPayload.GetProperty("id").GetString()!;
        Assert.Equal("PENDING_VERIFICATION", createdPayload.GetProperty("accountStatus").GetString());
        Assert.True(createdPayload.GetProperty("verificationEmailSent").GetBoolean());

        var createdUser = _store.Users.Single(u => u.Id == createdId);
        Assert.Equal("manager.new@campusjob.vn", createdUser.Email);
        Assert.Equal(AccountStatus.PendingVerification, createdUser.AccountStatus);
        Assert.Null(createdUser.EmailVerifiedAtUtc);
        var sentOtp = Assert.Single(_store.SentOtps);
        Assert.Equal("manager.new@campusjob.vn", sentOtp.Email);
        Assert.Equal(OtpPurpose.EmailVerification, sentOtp.Purpose);

        // Unverified account must not sign in before email OTP verification.
        using var unverifiedLogin = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "manager.new@campusjob.vn",
            password = "Password123!",
            clientType = "WEB"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, unverifiedLogin.StatusCode);
        var loginError = await unverifiedLogin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1005, loginError.GetProperty("Code").GetInt32());

        // Email OTP verification activates the account.
        using var verifyResponse = await _client.PostAsJsonAsync("/api/auth/verify-email", new
        {
            email = "manager.new@campusjob.vn",
            otpCode = sentOtp.Otp
        });
        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        Assert.Equal(AccountStatus.Active, createdUser.AccountStatus);
        Assert.NotNull(createdUser.EmailVerifiedAtUtc);

        // Verified account logs in cleanly and receives an active session token.
        using var activeLogin = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "manager.new@campusjob.vn",
            password = "Password123!",
            clientType = "WEB"
        });
        Assert.Equal(HttpStatusCode.OK, activeLogin.StatusCode);
        var tokens = await activeLogin.Content.ReadFromJsonAsync<JsonElement>();
        var userAccessToken = tokens.GetProperty("accessToken").GetString()!;
        Assert.Equal("ACTIVE", tokens.GetProperty("user").GetProperty("accountStatus").GetString());

        // Changing the user's email puts the account back into PendingVerification and revokes existing sessions.
        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/users/{createdId}")
        {
            Content = JsonContent.Create(new
            {
                userId = createdId,
                username = "manager_new",
                email = "  RENAMED.MANAGER@CampusJob.vn  ",
                fullName = "Quản lý đổi email"
            })
        };
        updateRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        using var updateResponse = await _client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);
        Assert.Equal("renamed.manager@campusjob.vn", createdUser.Email);
        Assert.Equal(AccountStatus.PendingVerification, createdUser.AccountStatus);
        Assert.Null(createdUser.EmailVerifiedAtUtc);

        // Previously issued access token must immediately fail JWT session validation.
        using var revokedTokenCall = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        revokedTokenCall.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userAccessToken);
        using var revokedTokenResponse = await _client.SendAsync(revokedTokenCall);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedTokenResponse.StatusCode);

        // Logging in with the updated email is blocked until re-verified.
        using var reloginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "renamed.manager@campusjob.vn",
            password = "Password123!",
            clientType = "WEB"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, reloginResponse.StatusCode);
        var reloginError = await reloginResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1005, reloginError.GetProperty("Code").GetInt32());
    }

    private sealed class InMemoryStore :
        IUserRepository,
        IUserAccountRepository,
        IUnitOfWork,
        IPasswordHasher,
        IAuthSessionService,
        IEmailSender,
        ISmsSender
    {
        public List<User> Users { get; } = [];
        public List<Role> Roles { get; } =
        [
            new Role { Id = 1, Name = "ADMIN" },
            new Role { Id = 2, Name = "MANAGER" },
            new Role { Id = 3, Name = "JOBSEEKER" },
            new Role { Id = 4, Name = "RECRUITER" }
        ];
        public List<(string Email, OtpPurpose Purpose, string Otp)> SentOtps { get; } = [];

        private readonly ConcurrentDictionary<(string Email, OtpPurpose Purpose), string> _activeOtps = new();
        private readonly ConcurrentDictionary<string, long> _authVersions = new();
        private readonly ConcurrentDictionary<string, AuthSessionData> _sessions = new();
        private readonly ConcurrentDictionary<string, byte> _revokedSessions = new();

        public User AddActiveUser(string id, string username, string email, string roleName)
        {
            var role = Roles.Single(r => r.Name == roleName);
            var user = new User
            {
                Id = id,
                Username = username,
                Email = email.Trim().ToLowerInvariant(),
                FullName = username,
                RoleId = role.Id,
                Role = role,
                AccountStatus = AccountStatus.Active,
                EmailVerifiedAtUtc = DateTime.UtcNow,
                PasswordHash = HashPassword("AdminPass123!"),
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            Users.Add(user);
            return user;
        }

        public Task<UserAccountAccess?> GetAccessAsync(string userId, CancellationToken cancellationToken = default)
        {
            var user = Users.SingleOrDefault(u => u.Id == userId);
            if (user == null) return Task.FromResult<UserAccountAccess?>(null);
            var roleName = user.Role?.Name ?? Roles.Single(r => r.Id == user.RoleId).Name;
            return Task.FromResult<UserAccountAccess?>(new UserAccountAccess(roleName, user.AccountStatus));
        }

        public Task<PaginatedResult<UserAccountDto>> GetPageAsync(string? search, string[] allowedRoles, AccountStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<UserAccountDetailDto?> GetDetailAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<User?> GetForUpdateAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default)
        {
            var user = Users.SingleOrDefault(u => u.Id == userId);
            if (user == null) return Task.FromResult<User?>(null);
            var roleName = user.Role?.Name ?? Roles.Single(r => r.Id == user.RoleId).Name;
            return Task.FromResult(allowedRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase) ? user : null);
        }

        public Task<bool> ExistsByUsernameExceptUserAsync(string username, string excludedUserId, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Any(u => u.Id != excludedUserId && string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExistsByEmailExceptUserAsync(string email, string excludedUserId, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Any(u => u.Id != excludedUserId && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

        public Task EnsureRoleProfileAsync(string userId, string roleName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AddAsync(User user, CancellationToken cancellationToken = default)
        {
            user.Role ??= Roles.Single(r => r.Id == user.RoleId);
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<User?> GetByIdWithRoleAsync(string id, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.SingleOrDefault(u => u.Id == id));

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.SingleOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.SingleOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)));

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.SingleOrDefault(u =>
                string.Equals(u.Email, identifier.Trim(), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Username, identifier.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default)
            => Task.FromResult<User?>(null);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Any(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Any(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
            => Task.FromResult(Roles.SingleOrDefault(r => string.Equals(r.Name, roleName, StringComparison.OrdinalIgnoreCase)));

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default) => AddAsync(user, cancellationToken);
        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public string HashPassword(string password) => "HASH:" + password;
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == HashPassword(password);

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_authVersions.GetOrAdd(userId, 1L));

        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_authVersions.AddOrUpdate(userId, 2L, (_, v) => v + 1));

        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
        {
            _sessions[session.SessionId] = session;
            return Task.CompletedTask;
        }

        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_sessions.TryGetValue(sessionId, out var session) ? session : null);

        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default)
        {
            var currentVersion = _authVersions.GetValueOrDefault(userId, 1L);
            return Task.FromResult(
                _sessions.TryGetValue(sessionId, out var session) &&
                !_revokedSessions.ContainsKey(sessionId) &&
                session.UserId == userId &&
                session.ExpiresAtUtc > DateTime.UtcNow &&
                session.AuthVersion == currentVersion &&
                tokenAuthVersion == currentVersion);
        }

        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
        {
            if (_sessions.TryGetValue(sessionId, out var session) && session.UserId == userId)
                _revokedSessions[sessionId] = 1;
            return Task.CompletedTask;
        }

        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            foreach (var pair in _sessions.Where(p => p.Value.UserId == userId).ToList())
                _revokedSessions[pair.Key] = 1;
            return Task.CompletedTask;
        }

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            var otp = "654321";
            _activeOtps[(email.Trim().ToLowerInvariant(), purpose)] = otp;
            return Task.FromResult(otp);
        }

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otp, CancellationToken cancellationToken = default)
        {
            var key = (email.Trim().ToLowerInvariant(), purpose);
            if (_activeOtps.TryGetValue(key, out var expected) && expected == otp)
            {
                _activeOtps.TryRemove(key, out _);
                return Task.FromResult(true);
            }
            return Task.FromResult(false);
        }

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            SentOtps.Add((to, purpose, otpCode));
            return Task.CompletedTask;
        }

        public Task SendSmsAsync(string phoneNumber, string message, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendOtpSmsAsync(string phoneNumber, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
