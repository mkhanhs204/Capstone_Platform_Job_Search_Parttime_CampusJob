using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class UserAccountHandlerTests
{
    private sealed class FakeAuthSessions : IAuthSessionService
    {
        public List<string> VersionChanges { get; } = [];
        public List<string> RevokedUsers { get; } = [];
        public List<(string Email, OtpPurpose Purpose, string Otp)> GeneratedOtps { get; } = [];
        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
        {
            VersionChanges.Add(userId);
            return Task.FromResult(2L);
        }
        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            RevokedUsers.Add(userId);
            return Task.CompletedTask;
        }
        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            const string otp = "123456";
            GeneratedOtps.Add((email, purpose, otp));
            return Task.FromResult(otp);
        }
        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otp, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool ShouldFail { get; set; }
        public List<(string To, string? Name, string Otp, OtpPurpose Purpose)> SentOtps { get; } = [];

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
            ShouldFail ? Task.FromException(new AppException(ErrorCode.EmailSendingFailed)) : Task.CompletedTask;

        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            if (ShouldFail) throw new AppException(ErrorCode.EmailSendingFailed);
            SentOtps.Add((to, recipientName, otpCode, purpose));
            return Task.CompletedTask;
        }
    }

    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "admin_user_id";
        public string? Email { get; set; } = "admin@campusjob.vn";
        public string? Role { get; set; } = "ADMIN";
        public bool IsAuthenticated { get; set; } = true;
    }

    private class FakePasswordHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"hashed_{password}";
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == $"hashed_{password}";
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class FakeUserAccountRepository : IUserAccountRepository
    {
        public Task EnsureRoleProfileAsync(string userId, string roleName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public readonly List<User> Users = new();
        public readonly List<Role> Roles = new();
        public readonly List<ModerationAction> ModerationActions = new();

        public Task<UserAccountAccess?> GetAccessAsync(string userId, CancellationToken cancellationToken = default)
        {
            var u = Users.FirstOrDefault(x => x.Id == userId);
            if (u == null) return Task.FromResult<UserAccountAccess?>(null);
            var roleName = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "UNKNOWN";
            return Task.FromResult<UserAccountAccess?>(new UserAccountAccess(roleName, u.AccountStatus));
        }

        public Task<PaginatedResult<UserAccountDto>> GetPageAsync(
            string? search,
            string[] allowedRoles,
            AccountStatus? status,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var query = Users.Where(u =>
            {
                var roleName = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "";
                return allowedRoles.Contains(roleName);
            });

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(u => u.Username.Contains(search) || u.Email.Contains(search) || (u.FullName != null && u.FullName.Contains(search)));
            }

            if (status.HasValue)
            {
                query = query.Where(u => u.AccountStatus == status.Value);
            }

            var total = query.Count();
            var items = query.Skip((pageNumber - 1) * pageSize).Take(pageSize).Select(u => new UserAccountDto(
                u.Id,
                u.Username,
                u.FullName,
                u.Email,
                Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "",
                u.AccountStatus.ToString().ToUpperInvariant(),
                u.CreatedAtUtc
            )).ToList();

            return Task.FromResult(new PaginatedResult<UserAccountDto>(items, total, pageNumber, pageSize));
        }

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)));
        }

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));
        }

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Roles.FirstOrDefault(r => r.Name.Equals(roleName, StringComparison.OrdinalIgnoreCase)));
        }

        public Task AddAsync(User user, CancellationToken cancellationToken = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task<UserAccountDetailDto?> GetDetailAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default)
        {
            var u = Users.FirstOrDefault(x => x.Id == userId);
            if (u == null) return Task.FromResult<UserAccountDetailDto?>(null);
            var roleName = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "";
            if (!allowedRoles.Contains(roleName)) return Task.FromResult<UserAccountDetailDto?>(null);

            return Task.FromResult<UserAccountDetailDto?>(new UserAccountDetailDto(
                u.Id,
                u.Username,
                u.Email,
                u.FullName,
                null,
                null,
                null,
                null,
                roleName,
                u.AccountStatus.ToString().ToUpperInvariant(),
                null,
                u.CreatedAtUtc,
                u.UpdatedAtUtc
            ));
        }

        public Task<User?> GetForUpdateAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default)
        {
            var u = Users.FirstOrDefault(x => x.Id == userId);
            if (u == null) return Task.FromResult<User?>(null);
            var roleName = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "";
            if (!allowedRoles.Contains(roleName)) return Task.FromResult<User?>(null);
            return Task.FromResult<User?>(u);
        }

        public Task<bool> ExistsByUsernameExceptUserAsync(string username, string excludedUserId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase) && u.Id != excludedUserId));
        }

        public Task<bool> ExistsByEmailExceptUserAsync(string email, string excludedUserId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase) && u.Id != excludedUserId));
        }

        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default)
        {
            ModerationActions.Add(action);
            return Task.CompletedTask;
        }
    }

    private static (FakeUserAccountRepository repo, FakeCurrentUser user, FakeUnitOfWork uow) SetupContext()
    {
        var repo = new FakeUserAccountRepository();
        repo.Roles.Add(new Role { Id = 1, Name = "ADMIN" });
        repo.Roles.Add(new Role { Id = 2, Name = "MANAGER" });
        repo.Roles.Add(new Role { Id = 3, Name = "JOBSEEKER" });
        repo.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });

        // Admin caller
        repo.Users.Add(new User
        {
            Id = "admin_user_id",
            Username = "admin",
            Email = "admin@campusjob.vn",
            RoleId = 1,
            AccountStatus = AccountStatus.Active
        });

        // Sample target user
        repo.Users.Add(new User
        {
            Id = "target_recruiter_id",
            Username = "recruiter1",
            Email = "recruiter1@gmail.com",
            FullName = "Công ty ABC",
            RoleId = 4,
            AccountStatus = AccountStatus.Active,
            EmailVerifiedAtUtc = DateTime.UtcNow
        });

        var currentUser = new FakeCurrentUser();
        var uow = new FakeUnitOfWork();

        return (repo, currentUser, uow);
    }

    [Fact]
    public async Task GetUserAccounts_AdminCaller_CanViewNonAdminAccounts()
    {
        var (repo, currentUser, _) = SetupContext();
        var handler = new GetUserAccountsHandler(repo, currentUser, new GetUserAccountsValidator());

        var query = new GetUserAccountsQuery(PageNumber: 1, PageSize: 10);
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items); // Only recruiter1, admin is excluded
        Assert.Equal("recruiter1", result.Value.Items.First().Username);
    }

    [Fact]
    public async Task GetUserAccounts_NonAdminNonManager_ThrowsForbidden()
    {
        var (repo, currentUser, _) = SetupContext();
        currentUser.UserId = "target_recruiter_id";
        currentUser.Role = "RECRUITER";

        var handler = new GetUserAccountsHandler(repo, currentUser, new GetUserAccountsValidator());

        await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetUserAccountsQuery(PageNumber: 1, PageSize: 10)));
    }

    [Theory]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    [InlineData("MANAGER")]
    public async Task CreateUserAccount_AdminCaller_Success(string role)
    {
        var (repo, currentUser, uow) = SetupContext();
        var sessions = new FakeAuthSessions();
        var emailSender = new FakeEmailSender();
        var handler = new CreateUserAccountHandler(
            repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator(), sessions, emailSender);

        var command = new CreateUserAccountCommand(
            Username: "student_new",
            Email: "Student@Gmail.com",
            FullName: "Nguyễn Văn A",
            Password: "Password123!",
            Role: role
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.Id));
        Assert.True(result.Value.VerificationEmailSent);
        Assert.Equal(1, uow.SaveChangesCalls);
        var created = Assert.Single(repo.Users, u => u.Username == "student_new");
        Assert.Equal("student@gmail.com", created.Email);
        Assert.Equal(AccountStatus.PendingVerification, created.AccountStatus);
        Assert.Null(created.EmailVerifiedAtUtc);
        var sentOtp = Assert.Single(emailSender.SentOtps);
        Assert.Equal("student@gmail.com", sentOtp.To);
        Assert.Equal("Nguyễn Văn A", sentOtp.Name);
        Assert.Equal(OtpPurpose.EmailVerification, sentOtp.Purpose);
    }

    [Fact]
    public async Task CreateUserAccount_WhenEmailSendingFails_StillPersistsPendingAccount()
    {
        var (repo, currentUser, uow) = SetupContext();
        var sessions = new FakeAuthSessions();
        var emailSender = new FakeEmailSender { ShouldFail = true };
        var handler = new CreateUserAccountHandler(
            repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator(), sessions, emailSender);

        var command = new CreateUserAccountCommand(
            Username: "student_mail_fail",
            Email: "mailfail@gmail.com",
            FullName: "Nguyễn Văn B",
            Password: "Password123!",
            Role: "JOBSEEKER"
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.False(result.Value.VerificationEmailSent);
        Assert.Equal(1, uow.SaveChangesCalls);
        var created = Assert.Single(repo.Users, u => u.Username == "student_mail_fail");
        Assert.Equal(AccountStatus.PendingVerification, created.AccountStatus);
        Assert.Null(created.EmailVerifiedAtUtc);
    }

    [Fact]
    public async Task CreateUserAccount_WhenRoleIsAdmin_ThrowsValidationException()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new CreateUserAccountHandler(repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator());

        var command = new CreateUserAccountCommand(
            Username: "admin_evil",
            Email: "evil@gmail.com",
            FullName: "Evil Admin",
            Password: "Password123!",
            Role: "ADMIN"
        );

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task CreateUserAccount_DuplicateUsername_ThrowsAppException()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new CreateUserAccountHandler(repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator());

        var command = new CreateUserAccountCommand(
            Username: "recruiter1", // already exists
            Email: "new_recruiter@gmail.com",
            FullName: "Tên Mới",
            Password: "Password123!",
            Role: "RECRUITER"
        );

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.UsernameAlreadyExists.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task UpdateUserAccount_ValidInput_Success()
    {
        var (repo, currentUser, uow) = SetupContext();
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new UpdateUserAccountValidator(), sessions);

        var command = new UpdateUserAccountCommand(
            UserId: "target_recruiter_id",
            Username: "recruiter1",
            Email: "  RECRUITER1_NEW@GMAIL.COM ",
            FullName: "Tên cập nhật",
            PhoneNumber: "0912345678"
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCalls);
        var updated = repo.Users.First(u => u.Id == "target_recruiter_id");
        Assert.Equal("recruiter1", updated.Username);
        Assert.Equal("recruiter1_new@gmail.com", updated.Email);
        Assert.Null(updated.EmailVerifiedAtUtc);
        Assert.Equal(AccountStatus.PendingVerification, updated.AccountStatus);
        Assert.Single(sessions.VersionChanges, "target_recruiter_id");
        Assert.Single(sessions.RevokedUsers, "target_recruiter_id");
    }

    [Fact]
    public async Task UpdateUserAccount_ChangedUsername_RejectsBeforeSavingProfileOrRevokingSessions()
    {
        var (repo, currentUser, uow) = SetupContext();
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new(), sessions);
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");

        var error = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(
            new(target.Id, "new_username", "changed@example.com", "Changed name")));

        Assert.Contains("Username", error.Errors.Keys);
        Assert.Equal("recruiter1", target.Username);
        Assert.Equal("recruiter1@gmail.com", target.Email);
        Assert.Equal(0, uow.SaveChangesCalls);
        Assert.Empty(sessions.VersionChanges);
        Assert.Empty(sessions.RevokedUsers);
    }

    [Fact]
    public async Task UpdateUserAccount_EmailDifferingOnlyByCase_NormalizesAndPreservesSessions()
    {
        var (repo, currentUser, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        var verifiedAt = target.EmailVerifiedAtUtc;
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new UpdateUserAccountValidator(), sessions);

        await handler.HandleAsync(new UpdateUserAccountCommand(
            target.Id,
            target.Username,
            "  RECRUITER1@GMAIL.COM  ",
            target.FullName!));

        Assert.Equal("recruiter1@gmail.com", target.Email);
        Assert.Equal(verifiedAt, target.EmailVerifiedAtUtc);
        Assert.Equal(AccountStatus.Active, target.AccountStatus);
        Assert.Empty(sessions.VersionChanges);
        Assert.Empty(sessions.RevokedUsers);
    }

    [Theory]
    [InlineData(" manager ", 2L)]
    [InlineData("JOBSEEKER", 3L)]
    [InlineData("RECRUITER", 4L)]
    public async Task UpdateUserAccount_RoleSelection_UpdatesRoleAndRevokesOnlyWhenChanged(string role, long expectedId)
    {
        var (repo, caller, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        var verifiedAt = target.EmailVerifiedAtUtc;
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, caller, new UpdateUserAccountValidator(), sessions);

        await handler.HandleAsync(new UpdateUserAccountCommand(target.Id, target.Username, target.Email, target.FullName!, Role: role));

        Assert.Equal(expectedId, target.RoleId);
        Assert.Equal(verifiedAt, target.EmailVerifiedAtUtc);
        Assert.Equal(AccountStatus.Active, target.AccountStatus);
        Assert.Equal(expectedId == 4 ? 0 : 1, sessions.VersionChanges.Count);
        Assert.Equal(expectedId == 4 ? 0 : 1, sessions.RevokedUsers.Count);
        Assert.All(sessions.RevokedUsers, id => Assert.Equal(target.Id, id));
        Assert.Equal(1, uow.SaveChangesCalls);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("")]
    [InlineData("UNKNOWN")]
    public async Task UpdateUserAccount_InvalidRole_DoesNotSaveOrChangeSessions(string role)
    {
        var (repo, caller, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, caller, new UpdateUserAccountValidator(), sessions);

        var error = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(
            new UpdateUserAccountCommand(target.Id, target.Username, target.Email, target.FullName!, Role: role)));

        Assert.Contains("Role", error.Errors.Keys);
        Assert.Equal(4, target.RoleId);
        Assert.Equal(0, uow.SaveChangesCalls);
        Assert.Empty(sessions.VersionChanges);
        Assert.Empty(sessions.RevokedUsers);
    }

    [Fact]
    public async Task UpdateUserAccount_NonAdminCannotChangeRoles()
    {
        var (repo, caller, uow) = SetupContext();
        caller.UserId = "target_recruiter_id";
        caller.Role = "RECRUITER";
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountHandler(repo, uow, caller, new UpdateUserAccountValidator(), sessions);

        var error = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new UpdateUserAccountCommand(caller.UserId, "recruiter1", "recruiter1@gmail.com", "Tên hợp lệ", Role: "MANAGER")));

        Assert.Equal(ErrorCode.AdminAccessRequired, error.ErrorCode);
        Assert.Equal(0, uow.SaveChangesCalls);
        Assert.Empty(sessions.VersionChanges);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task UpdateUserAccount_EmailChange_DoesNotRemoveRestrictions(AccountStatus status)
    {
        var (repo, currentUser, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        target.AccountStatus = status;
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new UpdateUserAccountValidator(), new FakeAuthSessions());

        await handler.HandleAsync(new UpdateUserAccountCommand(target.Id, target.Username,
            "new-address@gmail.com", target.FullName!));

        Assert.Null(target.EmailVerifiedAtUtc);
        Assert.Equal(status, target.AccountStatus);
    }

    [Fact]
    public async Task UpdateUserAccount_UnchangedEmail_PreservesVerificationAndActiveStatus()
    {
        var (repo, currentUser, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        var verifiedAt = target.EmailVerifiedAtUtc;
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new UpdateUserAccountValidator(), new FakeAuthSessions());

        await handler.HandleAsync(new UpdateUserAccountCommand(target.Id, target.Username,
            target.Email, "Tên đã cập nhật"));

        Assert.Equal(verifiedAt, target.EmailVerifiedAtUtc);
        Assert.Equal(AccountStatus.Active, target.AccountStatus);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked, false)]
    [InlineData(AccountStatus.Suspended, false)]
    [InlineData(AccountStatus.Deactivated, false)]
    [InlineData(AccountStatus.Blocked, true)]
    public async Task UpdateUserAccountStatus_Unlock_RequiresEmailVerificationBeforeActive(AccountStatus status, bool verified)
    {
        var (repo, currentUser, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        target.AccountStatus = status;
        target.EmailVerifiedAtUtc = verified ? DateTime.UtcNow : null;
        var handler = new UpdateUserAccountStatusHandler(repo, uow, currentUser, new UpdateUserAccountStatusValidator(), new FakeAuthSessions());

        await handler.HandleAsync(new UpdateUserAccountStatusCommand(target.Id, verified ? "ACTIVE" : "PENDING_VERIFICATION", "Mở khóa tài khoản"));

        Assert.Equal(verified ? AccountStatus.Active : AccountStatus.PendingVerification, target.AccountStatus);
        Assert.Equal(verified ? "ACTIVE" : "PENDING_VERIFICATION", Assert.Single(repo.ModerationActions).NewStatus);
        Assert.Equal(1, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task UpdateUserAccountStatus_ChangeToBlocked_RecordsAuditModerationAction()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new UpdateUserAccountStatusHandler(repo, uow, currentUser, new UpdateUserAccountStatusValidator(), new FakeAuthSessions());

        var command = new UpdateUserAccountStatusCommand(
            UserId: "target_recruiter_id",
            Status: "BLOCKED",
            Reason: "Vi phạm chính sách nền tảng đăng tin spam."
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCalls);
        var target = repo.Users.First(u => u.Id == "target_recruiter_id");
        Assert.Equal(AccountStatus.Blocked, target.AccountStatus);

        Assert.Single(repo.ModerationActions);
        var modAction = repo.ModerationActions[0];
        Assert.Equal("admin_user_id", modAction.ModeratorId);
        Assert.Equal("target_recruiter_id", modAction.TargetId);
        Assert.Equal(ModerationActionAction.ChangeAccountStatus, modAction.Action);
        Assert.Equal("BLOCKED", modAction.NewStatus);
        Assert.Equal("ACTIVE", modAction.PreviousStatus);
    }

    [Fact]
    public async Task UpdateUserAccountStatus_SameStatus_ReturnsFailure()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new UpdateUserAccountStatusHandler(repo, uow, currentUser, new UpdateUserAccountStatusValidator(), new FakeAuthSessions());

        var command = new UpdateUserAccountStatusCommand(
            UserId: "target_recruiter_id",
            Status: "ACTIVE", // Target is already ACTIVE
            Reason: "Không thay đổi gì cả"
        );

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));

        Assert.Equal(ErrorCode.UserAccountAlreadyHasStatus, ex.ErrorCode);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Theory]
    [InlineData(AccountStatus.PendingVerification, false, "ACTIVE", false)]
    [InlineData(AccountStatus.Active, true, "PENDING_VERIFICATION", false)]
    [InlineData(AccountStatus.Active, false, "PENDING_VERIFICATION", true)]
    public async Task UpdateUserAccountStatus_InvalidTransition_DoesNotSaveAuditOrRevokeSessions(
        AccountStatus current, bool verified, string requested, bool sameStatus)
    {
        var (repo, caller, uow) = SetupContext();
        var target = repo.Users.Single(user => user.Id == "target_recruiter_id");
        target.AccountStatus = current;
        target.EmailVerifiedAtUtc = verified ? DateTime.UtcNow : null;
        var sessions = new FakeAuthSessions();
        var handler = new UpdateUserAccountStatusHandler(repo, uow, caller, new UpdateUserAccountStatusValidator(), sessions);
        var command = new UpdateUserAccountStatusCommand(target.Id, requested, "Lý do thay đổi trạng thái");

        if (sameStatus)
        {
            var error = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
            Assert.Equal(ErrorCode.UserAccountAlreadyHasStatus, error.ErrorCode);
        }
        else
        {
            var error = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
            Assert.Contains("Status", error.Errors.Keys);
        }
        Assert.Equal(current, target.AccountStatus);
        Assert.Equal(0, uow.SaveChangesCalls);
        Assert.Empty(repo.ModerationActions);
        Assert.Empty(sessions.VersionChanges);
        Assert.Empty(sessions.RevokedUsers);
    }

    [Fact]
    public async Task UpdateUserAccountStatus_BlockUser_SendsNotificationWithReason()
    {
        var (repo, currentUser, uow) = SetupContext();
        var notifications = new FakeModerationNotificationService();
        var handler = new UpdateUserAccountStatusHandler(
            repo, uow, currentUser, new UpdateUserAccountStatusValidator(), new FakeAuthSessions(), notifications);

        var command = new UpdateUserAccountStatusCommand(
            UserId: "target_recruiter_id",
            Status: "BLOCKED",
            Reason: "  Vi phạm quy định đăng tin lừa đảo  "
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        var sent = Assert.Single(notifications.AccountStatusNotifications);
        Assert.Equal("target_recruiter_id", sent.UserId);
        Assert.Equal("recruiter1@gmail.com", sent.Email);
        Assert.Equal(AccountStatus.Blocked, sent.Status);
        Assert.Equal("Vi phạm quy định đăng tin lừa đảo", sent.Reason);
    }

    private sealed class FakeModerationNotificationService : IModerationNotificationService
    {
        public List<(string UserId, string? Email, string? Name, AccountStatus Status, string Reason)> AccountStatusNotifications { get; } = new();

        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyUserAccountStatusChangedAsync(
            string userId,
            string? recipientEmail,
            string? recipientName,
            AccountStatus newStatus,
            string reason,
            CancellationToken cancellationToken = default)
        {
            AccountStatusNotifications.Add((userId, recipientEmail, recipientName, newStatus, reason));
            return Task.CompletedTask;
        }
    }
}
