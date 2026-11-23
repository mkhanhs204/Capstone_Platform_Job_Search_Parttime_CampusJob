using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationSummary;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetUserAccountDetailAndModerationSummaryHandlerTests
{
    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "admin-1";
        public string? Email { get; set; } = "admin@campusjob.vn";
        public string? Role { get; set; } = "ADMIN";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FakeUserAccountRepository : IUserAccountRepository
    {
        public readonly Dictionary<string, UserAccountAccess> AccessMap = new();
        public readonly List<User> Users = new();
        public readonly List<Role> Roles = new();

        public Task EnsureRoleProfileAsync(string userId, string roleName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<UserAccountAccess?> GetAccessAsync(string userId, CancellationToken cancellationToken = default)
        {
            if (AccessMap.TryGetValue(userId, out var mapped))
                return Task.FromResult<UserAccountAccess?>(mapped);

            var u = Users.FirstOrDefault(x => x.Id == userId);
            if (u == null) return Task.FromResult<UserAccountAccess?>(null);
            var roleName = Roles.FirstOrDefault(r => r.Id == u.RoleId)?.Name ?? "UNKNOWN";
            return Task.FromResult<UserAccountAccess?>(new UserAccountAccess(roleName, u.AccountStatus));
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
                u.PhoneNumber,
                u.DateOfBirth,
                u.Gender?.ToString().ToUpperInvariant(),
                u.AvatarUrl,
                roleName,
                u.AccountStatus.ToString().ToUpperInvariant(),
                u.EmailVerifiedAtUtc,
                u.CreatedAtUtc,
                u.UpdatedAtUtc
            ));
        }

        public Task<PaginatedResult<UserAccountDto>> GetPageAsync(string? search, string[] allowedRoles, AccountStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddAsync(User user, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<User?> GetForUpdateAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByUsernameExceptUserAsync(string username, string excludedUserId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByEmailExceptUserAsync(string email, string excludedUserId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakeAIModerationPolicyRepository : IAIModerationPolicyRepository
    {
        public AIModerationSummaryDto SummaryToReturn { get; set; } = new(10, 8, 25, 20, 5, 2, 1);

        public Task<AIModerationSummaryDto> GetSummaryAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(SummaryToReturn);

        public Task<PaginatedResult<AIModerationPolicyDto>> GetPageAsync(string? search, ModerationRuleRuleScope? scope, bool? isActive, ModerationRuleModerationAction? moderationAction, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task AddAsync(ModerationRule policy, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ModerationRule?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private static FakeUserAccountRepository SetupUserAccountRepo()
    {
        var repo = new FakeUserAccountRepository();
        repo.Roles.AddRange(new[]
        {
            new Role { Id = 1, Name = "ADMIN" },
            new Role { Id = 2, Name = "MANAGER" },
            new Role { Id = 3, Name = "JOBSEEKER" },
            new Role { Id = 4, Name = "RECRUITER" }
        });
        repo.Users.AddRange(new[]
        {
            new User { Id = "admin-1", Username = "admin1", Email = "admin@campusjob.vn", RoleId = 1, AccountStatus = AccountStatus.Active },
            new User { Id = "manager-1", Username = "manager1", Email = "manager1@campusjob.vn", RoleId = 2, AccountStatus = AccountStatus.Active },
            new User { Id = "manager-2", Username = "manager2", Email = "manager2@campusjob.vn", RoleId = 2, AccountStatus = AccountStatus.Active },
            new User { Id = "seeker-1", Username = "seeker1", Email = "seeker1@campusjob.vn", RoleId = 3, AccountStatus = AccountStatus.Active },
            new User { Id = "recruiter-1", Username = "recruiter1", Email = "recruiter1@campusjob.vn", RoleId = 4, AccountStatus = AccountStatus.Active }
        });
        return repo;
    }

    [Fact]
    public async Task GetUserAccountDetail_WhenAdminRequestsManagerDetail_ReturnsSuccess()
    {
        var repo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = "admin-1", Role = "ADMIN", IsAuthenticated = true };
        var handler = new GetUserAccountDetailHandler(repo, currentUser, new GetUserAccountDetailValidator());

        var result = await handler.HandleAsync(new GetUserAccountDetailQuery("manager-2"));

        Assert.True(result.IsSuccess);
        Assert.Equal("manager-2", result.Value.Id);
        Assert.Equal("MANAGER", result.Value.Role);
    }

    [Fact]
    public async Task GetUserAccountDetail_WhenManagerRequestsJobSeekerDetail_ReturnsSuccess()
    {
        var repo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var handler = new GetUserAccountDetailHandler(repo, currentUser, new GetUserAccountDetailValidator());

        var result = await handler.HandleAsync(new GetUserAccountDetailQuery("seeker-1"));

        Assert.True(result.IsSuccess);
        Assert.Equal("seeker-1", result.Value.Id);
        Assert.Equal("JOBSEEKER", result.Value.Role);
    }

    [Fact]
    public async Task GetUserAccountDetail_WhenManagerRequestsAnotherManagerDetail_ThrowsUserAccountNotFound()
    {
        var repo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var handler = new GetUserAccountDetailHandler(repo, currentUser, new GetUserAccountDetailValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetUserAccountDetailQuery("manager-2")));

        Assert.Equal(ErrorCode.UserAccountNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task GetUserAccountDetail_WhenUnauthenticated_ThrowsAuthenticationRequired()
    {
        var repo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = null, IsAuthenticated = false };
        var handler = new GetUserAccountDetailHandler(repo, currentUser, new GetUserAccountDetailValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetUserAccountDetailQuery("seeker-1")));

        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task GetUserAccountDetail_WhenCallerAccountInactive_ThrowsAdminAccessRequired(AccountStatus status)
    {
        var repo = SetupUserAccountRepo();
        repo.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", status);
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var handler = new GetUserAccountDetailHandler(repo, currentUser, new GetUserAccountDetailValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetUserAccountDetailQuery("seeker-1")));

        Assert.Equal(ErrorCode.AdminAccessRequired, ex.ErrorCode);
    }

    [Fact]
    public void GetUserAccountDetailValidator_WhenUserIdIsEmptyOrTooLong_ThrowsValidationException()
    {
        var validator = new GetUserAccountDetailValidator();

        Assert.Throws<ValidationException>(() => validator.Validate(new GetUserAccountDetailQuery("   ")));
        Assert.Throws<ValidationException>(() => validator.Validate(new GetUserAccountDetailQuery(new string('a', 51))));
    }

    [Fact]
    public async Task GetAIModerationSummary_WhenAuthorizedAdmin_ReturnsSummary()
    {
        var policyRepo = new FakeAIModerationPolicyRepository
        {
            SummaryToReturn = new AIModerationSummaryDto(15, 12, 40, 35, 8, 3, 2)
        };
        var userRepo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = "admin-1", Role = "ADMIN", IsAuthenticated = true };
        var accessGuard = new AnalyticsAccessGuard(currentUser, userRepo);
        var handler = new GetAIModerationSummaryHandler(accessGuard, policyRepo, new FakeClock());

        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(15, result.Value.TotalPolicies);
        Assert.Equal(12, result.Value.ActivePolicies);
        Assert.Equal(40, result.Value.ActionsLast7Days);
        Assert.Equal(8, result.Value.FlaggedContent);
    }

    [Fact]
    public async Task GetAIModerationSummary_WhenCallerIsManagerOrRecruiter_ThrowsAnalyticsForbidden()
    {
        var policyRepo = new FakeAIModerationPolicyRepository();
        var userRepo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var accessGuard = new AnalyticsAccessGuard(currentUser, userRepo);
        var handler = new GetAIModerationSummaryHandler(accessGuard, policyRepo, new FakeClock());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync());

        Assert.Equal(ErrorCode.AnalyticsForbidden, ex.ErrorCode);
    }

    [Fact]
    public async Task GetAIModerationSummary_WhenUnauthenticated_ThrowsAuthenticationRequired()
    {
        var policyRepo = new FakeAIModerationPolicyRepository();
        var userRepo = SetupUserAccountRepo();
        var currentUser = new FakeCurrentUser { UserId = null, IsAuthenticated = false };
        var accessGuard = new AnalyticsAccessGuard(currentUser, userRepo);
        var handler = new GetAIModerationSummaryHandler(accessGuard, policyRepo, new FakeClock());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync());

        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }
}
