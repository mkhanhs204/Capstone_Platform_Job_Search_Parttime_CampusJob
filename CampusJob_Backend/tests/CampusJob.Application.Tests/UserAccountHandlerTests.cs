using CampusJob.Application.Abstractions.Common;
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
            var items = query.Skip((pageNumber - 1) * pageSize).Take(pageSize).Select(u => new UserAccountDto
            {
                Id = u.Id,
                Username = u.Username,
                FullName = u.FullName,
                Email = u.Email,
                Role = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "",
                AccountStatus = u.AccountStatus.ToString().ToUpperInvariant(),
                CreatedAtUtc = u.CreatedAtUtc
            }).ToList();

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

            return Task.FromResult<UserAccountDetailDto?>(new UserAccountDetailDto
            {
                Id = u.Id,
                Username = u.Username,
                Email = u.Email,
                FullName = u.FullName,
                Role = roleName,
                AccountStatus = u.AccountStatus.ToString().ToUpperInvariant()
            });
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
            AccountStatus = AccountStatus.Active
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

        var query = new GetUserAccountsQuery { PageNumber = 1, PageSize = 10 };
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

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.HandleAsync(new GetUserAccountsQuery { PageNumber = 1, PageSize = 10 }));
    }

    [Fact]
    public async Task CreateUserAccount_AdminCaller_Success()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new CreateUserAccountHandler(repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator());

        var command = new CreateUserAccountCommand
        {
            Username = "student_new",
            Email = "student@gmail.com",
            FullName = "Nguyễn Văn A",
            Password = "Password123!",
            Role = "JOBSEEKER"
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(1, uow.SaveChangesCalls);
        Assert.Contains(repo.Users, u => u.Username == "student_new");
    }

    [Fact]
    public async Task CreateUserAccount_WhenRoleIsAdmin_ThrowsValidationException()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new CreateUserAccountHandler(repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator());

        var command = new CreateUserAccountCommand
        {
            Username = "admin_evil",
            Email = "evil@gmail.com",
            FullName = "Evil Admin",
            Password = "Password123!",
            Role = "ADMIN"
        };

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task CreateUserAccount_DuplicateUsername_ReturnsFailure()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new CreateUserAccountHandler(repo, uow, currentUser, new FakePasswordHasher(), new CreateUserAccountValidator());

        var command = new CreateUserAccountCommand
        {
            Username = "recruiter1", // already exists
            Email = "new_recruiter@gmail.com",
            FullName = "Tên Mới",
            Password = "Password123!",
            Role = "RECRUITER"
        };

        var result = await handler.HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Contains("đã được sử dụng", result.Error);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task UpdateUserAccount_ValidInput_Success()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new UpdateUserAccountHandler(repo, uow, currentUser, new UpdateUserAccountValidator());

        var command = new UpdateUserAccountCommand
        {
            UserId = "target_recruiter_id",
            Username = "recruiter1_updated",
            Email = "recruiter1_new@gmail.com",
            FullName = "Tên cập nhật",
            PhoneNumber = "0912345678"
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCalls);
        var updated = repo.Users.First(u => u.Id == "target_recruiter_id");
        Assert.Equal("recruiter1_updated", updated.Username);
        Assert.Equal("recruiter1_new@gmail.com", updated.Email);
    }

    [Fact]
    public async Task UpdateUserAccountStatus_ChangeToBlocked_RecordsAuditModerationAction()
    {
        var (repo, currentUser, uow) = SetupContext();
        var handler = new UpdateUserAccountStatusHandler(repo, uow, currentUser, new UpdateUserAccountStatusValidator());

        var command = new UpdateUserAccountStatusCommand
        {
            UserId = "target_recruiter_id",
            Status = "BLOCKED",
            Reason = "Vi phạm chính sách nền tảng đăng tin spam."
        };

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
        var handler = new UpdateUserAccountStatusHandler(repo, uow, currentUser, new UpdateUserAccountStatusValidator());

        var command = new UpdateUserAccountStatusCommand
        {
            UserId = "target_recruiter_id",
            Status = "ACTIVE", // Target is already ACTIVE
            Reason = "Không thay đổi gì cả"
        };

        var result = await handler.HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Contains("đang ở trạng thái này", result.Error);
        Assert.Equal(0, uow.SaveChangesCalls);
    }
}
