using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Logout;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Integration.Tests;

public class AuthSecurityHardeningIntegrationTests
{
    // =========================================================================
    // UTC115 / TC-SEC-014 / TC-SEC-037: JWT missing sid fails closed
    // =========================================================================

    [Fact]
    public async Task JwtOnTokenValidated_ShouldFailClosed_WhenSidClaimIsMissing()
    {
        const string secret = "your-jwt-secret-key-at-least-32-chars";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = secret,
                ["Jwt:Issuer"] = "CampusJob.API",
                ["Jwt:Audience"] = "CampusJob.Client"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddJwtAuthentication(config);
        using var provider = services.BuildServiceProvider();

        var optionsMonitor = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>();
        var jwtOptions = optionsMonitor.Get(JwtBearerDefaults.AuthenticationScheme);

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("av", "1")
            // Intentionally omitting "sid"
        }, JwtBearerDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);
        var scheme = new Microsoft.AspNetCore.Authentication.AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));

        var validatedContext = new TokenValidatedContext(httpContext, scheme, jwtOptions)
        {
            Principal = principal,
            SecurityToken = new JwtSecurityToken()
        };

        await jwtOptions.Events.OnTokenValidated(validatedContext);

        Assert.NotNull(validatedContext.Result);
        Assert.NotNull(validatedContext.Result!.Failure);
        Assert.Contains("session", validatedContext.Result.Failure!.Message, StringComparison.OrdinalIgnoreCase);
    }

    // =========================================================================
    // UTC116 / TC-SEC-015 / TC-SEC-038:
    // Secure __Host-cjs_rt cookie delete + Web ChangePassword hides RefreshToken + Cache-Control: no-store
    // =========================================================================

    [Fact]
    public async Task AuthController_LogoutAndChangePassword_ShouldDeleteCookieWithSecureFlagsAndHideWebRefreshToken()
    {
        var activeUser = new User
        {
            Id = "u-1",
            Username = "webuser",
            Email = "web@campusjob.vn",
            PasswordHash = "HASHED_OldPass@123",
            AccountStatus = AccountStatus.Active,
            RoleId = 1,
            Role = new Role { Id = 1, Name = "JOBSEEKER" }
        };

        var repo = new MiniUserRepo(activeUser);
        var uow = new MiniUow();
        var hasher = new MiniHasher();
        var sessions = new MiniSessionService();
        var tokens = new MiniTokenService();
        var email = new MiniEmailSender();
        var currentUser = new MiniCurrentUser("u-1", "sid-web-1");

        var controller = new AuthController(
            new RegisterHandler(repo, uow, hasher, sessions, email),
            new VerifyEmailOtpHandler(repo, uow, sessions),
            new ResendOtpHandler(repo, sessions, email),
            new LoginHandler(repo, hasher, tokens, sessions),
            new LogoutHandler(sessions, currentUser),
            new RefreshTokenHandler(repo, tokens, sessions),
            new ForgotPasswordHandler(repo, sessions, email),
            new ResetPasswordHandler(repo, uow, hasher, sessions),
            new ChangePasswordHandler(repo, uow, hasher, sessions, tokens, currentUser));

        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = "__Host-cjs_rt=sid-web-1.existing-secret";
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "u-1"),
            new Claim("sid", "sid-web-1")
        }, "Test"));
        controller.ControllerContext = new ControllerContext { HttpContext = http };

        // 1. ChangePassword with staySignedIn=true on Web (cookie present) must hide RefreshToken in JSON & set Cache-Control: no-store
        var cpResult = await controller.ChangePassword(new ChangePasswordCommand
        {
            CurrentPassword = "OldPass@123",
            NewPassword = "NewPass@456",
            ConfirmNewPassword = "NewPass@456",
            StaySignedIn = true
        }, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(cpResult);
        var dto = Assert.IsType<ChangePasswordResultDto>(okResult.Value);
        Assert.True(dto.StayedSignedIn);
        Assert.Null(dto.RefreshToken);
        Assert.Equal("no-store", http.Response.Headers.CacheControl.ToString());

        // 2. Logout must delete __Host-cjs_rt with Secure; HttpOnly; SameSite=Strict; Path=/
        http.Response.Headers.Clear();
        await controller.Logout(CancellationToken.None);
        var setCookie = http.Response.Headers.SetCookie.ToString();
        Assert.Contains("__Host-cjs_rt=", setCookie);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-store", http.Response.Headers.CacheControl.ToString());
    }

    // =========================================================================
    // UTC117 / UIT-ACT-16 / TC-SEC-044:
    // UnverifiedAccountPrunerWorker uses UpdatedAtUtc & excludes MANAGER/ADMIN
    // =========================================================================

    [Fact]
    public async Task UnverifiedAccountPrunerWorker_ShouldUseUpdatedAtUtcAndPreservePrivilegedRoles()
    {
        var dbName = $"pruner_test_{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddDbContext<CampusJobDbContext>(opt => opt.UseInMemoryDatabase(dbName));
        using var provider = services.BuildServiceProvider();

        using (var seedScope = provider.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var seekerRole = new Role { Id = 1, Name = "JOBSEEKER" };
            var managerRole = new Role { Id = 3, Name = "MANAGER" };
            db.Roles.AddRange(seekerRole, managerRole);

            // 1. Admin-edited old account (Created 10d ago, Updated 1h ago) -> MUST NOT be pruned
            db.Users.Add(new User
            {
                Id = "u-recently-updated",
                Username = "recent_edit",
                Email = "recent@campusjob.vn",
                FullName = "Recently Edited",
                AccountStatus = AccountStatus.PendingVerification,
                EmailVerifiedAtUtc = null,
                RoleId = 1,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-10),
                UpdatedAtUtc = DateTime.UtcNow.AddHours(-1)
            });

            // 2. PendingVerification MANAGER created & updated 10d ago -> MUST NOT be pruned
            db.Users.Add(new User
            {
                Id = "u-pending-manager",
                Username = "mgr_unverified",
                Email = "mgr@campusjob.vn",
                FullName = "Pending Manager",
                AccountStatus = AccountStatus.PendingVerification,
                EmailVerifiedAtUtc = null,
                RoleId = 3,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-10),
                UpdatedAtUtc = DateTime.UtcNow.AddDays(-10)
            });

            // 3. Stale public JOBSEEKER created & updated 10d ago -> MUST be pruned
            db.Users.Add(new User
            {
                Id = "u-stale-seeker",
                Username = "stale_seeker",
                Email = "stale@campusjob.vn",
                FullName = "Stale Seeker",
                AccountStatus = AccountStatus.PendingVerification,
                EmailVerifiedAtUtc = null,
                RoleId = 1,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-10),
                UpdatedAtUtc = DateTime.UtcNow.AddDays(-10)
            });

            await db.SaveChangesAsync();
        }

        var worker = new UnverifiedAccountPrunerWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<UnverifiedAccountPrunerWorker>.Instance,
            Options.Create(new UnverifiedAccountPrunerOptions { Enabled = true, RetentionHours = 24, BatchSize = 50 }));

        var prunedCount = await worker.RunOnceAsync();

        Assert.Equal(1, prunedCount);

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var remainingIds = await verifyDb.Users.Select(u => u.Id).ToListAsync();
        Assert.Contains("u-recently-updated", remainingIds);
        Assert.Contains("u-pending-manager", remainingIds);
        Assert.DoesNotContain("u-stale-seeker", remainingIds);
    }

    // Minimal doubles
    private sealed class MiniCurrentUser(string uid, string sid) : ICurrentUser
    {
        public string? UserId => uid;
        public string? Email => null;
        public string? Role => "JOBSEEKER";
        public string? SessionId => sid;
        public bool IsAuthenticated => true;
    }

    private sealed class MiniUserRepo(User user) : IUserRepository
    {
        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken ct = default) => Task.FromResult(false);
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken ct = default) => Task.FromResult<Role?>(user.Role);
        public Task AddUserAsync(User u, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddJobSeekerProfileAsync(JobSeeker j, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddRecruiterProfileAsync(Recruiter r, RecruiterQuota q, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class MiniUow : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task BeginReadCommittedTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class MiniHasher : IPasswordHasher
    {
        public string HashPassword(string p) => $"HASHED_{p}";
        public bool VerifyPassword(string p, string h) => h == $"HASHED_{p}";
    }

    private sealed class MiniEmailSender : IEmailSender
    {
        public Task SendOtpEmailAsync(string toEmail, string recipientName, string otpCode, OtpPurpose purpose, CancellationToken ct = default) => Task.CompletedTask;
        public Task SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class MiniTokenService : ITokenService
    {
        public int AccessTokenExpirySeconds => 900;
        public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion) => "new-jwt";
        public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null) =>
            new(existingSessionId ?? "sid-web-1", "sid-web-1.new-secret", "new-hash", existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7));
        public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string hashedToken)
        {
            sessionId = "sid-web-1";
            hashedToken = "old-hash";
            return true;
        }
    }

    private sealed class MiniSessionService : IAuthSessionService
    {
        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken ct = default) => Task.FromResult(1L);
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken ct = default) => Task.FromResult(2L);
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken ct = default) =>
            Task.FromResult<AuthSessionData?>(new AuthSessionData("sid-web-1", "u-1", "old-hash", "WEB", 1L, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddDays(7), DateTime.UtcNow.AddMinutes(-5)));
        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken ct = default) => Task.FromResult(true);
        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken ct = default) => Task.FromResult("123456");
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken ct = default) => Task.FromResult(true);
        public Task RecordFailedLoginAsync(string email, CancellationToken ct = default) => Task.CompletedTask;
        public Task ClearFailedLoginAsync(string email, CancellationToken ct = default) => Task.CompletedTask;
    }
}
