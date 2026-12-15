using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class AIModerationPolicyHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "admin_user_id";
        public string? Email { get; set; } = "admin@campusjob.vn";
        public string? Role { get; set; } = "ADMIN";
        public bool IsAuthenticated { get; set; } = true;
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

        public readonly Dictionary<string, UserAccountAccess> AccessMap = new();

        public Task<UserAccountAccess?> GetAccessAsync(string userId, CancellationToken cancellationToken = default)
        {
            AccessMap.TryGetValue(userId, out var access);
            return Task.FromResult(access);
        }

        public Task<PaginatedResult<UserAccountDto>> GetPageAsync(string? search, string[] allowedRoles, AccountStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddAsync(User user, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<UserAccountDetailDto?> GetDetailAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<User?> GetForUpdateAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByUsernameExceptUserAsync(string username, string excludedUserId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByEmailExceptUserAsync(string email, string excludedUserId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private class FakeAIModerationPolicyRepository : IAIModerationPolicyRepository
    {
        public Task<AIModerationSummaryDto> GetSummaryAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public readonly List<ModerationRule> Rules = new();
        private long _idCounter = 1;

        public Task<PaginatedResult<AIModerationPolicyDto>> GetPageAsync(
            string? search,
            ModerationRuleRuleScope? scope,
            bool? isActive,
            ModerationRuleModerationAction? moderationAction,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<ModerationRule> query = Rules;

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(r => r.RuleName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (scope.HasValue)
            {
                query = query.Where(r => r.RuleScope == scope.Value);
            }

            if (isActive.HasValue)
            {
                query = query.Where(r => r.IsActive == isActive.Value);
            }

            if (moderationAction.HasValue)
            {
                query = query.Where(r => r.ModerationAction == moderationAction.Value);
            }

            var total = query.Count();
            var items = query
                .OrderBy(r => r.CreatedAtUtc)
                .ThenBy(r => r.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new AIModerationPolicyDto(
                    r.Id,
                    r.RuleName,
                    r.RuleScope switch
                    {
                        ModerationRuleRuleScope.Job => "JOB",
                        ModerationRuleRuleScope.Post => "POST",
                        ModerationRuleRuleScope.Comment => "COMMENT",
                        ModerationRuleRuleScope.Review => "REVIEW",
                        ModerationRuleRuleScope.All => "ALL",
                        _ => "UNKNOWN"
                    },
                    r.ConfidenceThreshold,
                    r.ModerationAction switch
                    {
                        ModerationRuleModerationAction.Flag => "FLAG",
                        ModerationRuleModerationAction.Hide => "HIDE",
                        ModerationRuleModerationAction.PendingReview => "PENDING_REVIEW",
                        _ => "UNKNOWN"
                    },
                    r.IsActive,
                    r.CreatedAtUtc,
                    r.UpdatedAtUtc
                ))
                .ToList();

            return Task.FromResult(new PaginatedResult<AIModerationPolicyDto>(items, total, pageNumber, pageSize));
        }

        public Task AddAsync(ModerationRule policy, CancellationToken cancellationToken = default)
        {
            if (policy.Id == 0)
            {
                policy.Id = _idCounter++;
            }
            Rules.Add(policy);
            return Task.CompletedTask;
        }

        public Task<ModerationRule?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Rules.FirstOrDefault(r => r.Id == id));
        }
    }

    // ==========================================
    // 1. GET POLICIES TESTS
    // ==========================================

    [Fact]
    public async Task GetPolicies_WhenUnauthenticated_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser { IsAuthenticated = false, UserId = null };
        var userRepo = new FakeUserAccountRepository();
        var policyRepo = new FakeAIModerationPolicyRepository();
        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetAIModerationPoliciesQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetPolicies_WhenUserNotAdmin_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser { UserId = "manager_1" };
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["manager_1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetAIModerationPoliciesQuery()));
        Assert.Equal(ErrorCode.AdminAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetPolicies_WhenAdminInactive_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser { UserId = "admin_blocked" };
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_blocked"] = new UserAccountAccess("ADMIN", AccountStatus.Blocked);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetAIModerationPoliciesQuery()));
        Assert.Equal(ErrorCode.AdminAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData("COMMENT")]
    [InlineData(" review ")]
    public void RetiredScopesCannotBeFilteredOrUsedForUpdates(string scope)
    {
        Assert.Throws<ValidationException>(() => new GetAIModerationPoliciesValidator()
            .Validate(new GetAIModerationPoliciesQuery(Scope: scope)));
        Assert.Throws<ValidationException>(() => new UpdateAIModerationPolicyValidator()
            .Validate(new UpdateAIModerationPolicyCommand("Rule", scope, 80, "FLAG", true, 1)));
    }

    [Fact]
    public async Task GetPolicies_WhenInvalidScope_ShouldThrowValidationException()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        var query = new GetAIModerationPoliciesQuery(Scope: "INVALID_SCOPE");
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(query));
    }

    [Fact]
    public async Task GetPolicies_WhenValidAdmin_ShouldReturnFilteredResults()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();

        policyRepo.Rules.Add(new ModerationRule
        {
            Id = 1,
            RuleName = "Check Job Hate Speech",
            RuleScope = ModerationRuleRuleScope.Job,
            ConfidenceThreshold = 85.5m,
            ModerationAction = ModerationRuleModerationAction.PendingReview,
            IsActive = true
        });
        policyRepo.Rules.Add(new ModerationRule
        {
            Id = 2,
            RuleName = "Check Post Spam",
            RuleScope = ModerationRuleRuleScope.Post,
            ConfidenceThreshold = 90.0m,
            ModerationAction = ModerationRuleModerationAction.Hide,
            IsActive = false
        });

        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        // Query with search and filter
        var result = await handler.HandleAsync(new GetAIModerationPoliciesQuery(
            Search: "Hate",
            Scope: "JOB",
            IsActive: true,
            PageNumber: 1,
            PageSize: 10
        ));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalCount);
        Assert.Single(result.Value.Items);
        var item = result.Value.Items.First();
        Assert.Equal("Check Job Hate Speech", item.RuleName);
        Assert.Equal("JOB", item.RuleScope);
        Assert.Equal("PENDING_REVIEW", item.ModerationAction);
    }

    [Fact]
    public async Task GetPolicies_WhenModerationActionFilterProvided_ShouldFilterOnServerAndRejectInvalidAction()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();

        policyRepo.Rules.Add(new ModerationRule
        {
            Id = 1,
            RuleName = "Rule Flag",
            RuleScope = ModerationRuleRuleScope.All,
            ConfidenceThreshold = 80m,
            ModerationAction = ModerationRuleModerationAction.Flag,
            IsActive = true
        });
        policyRepo.Rules.Add(new ModerationRule
        {
            Id = 2,
            RuleName = "Rule Hide",
            RuleScope = ModerationRuleRuleScope.All,
            ConfidenceThreshold = 90m,
            ModerationAction = ModerationRuleModerationAction.Hide,
            IsActive = true
        });

        var handler = new GetAIModerationPoliciesHandler(policyRepo, userRepo, currentUser, new GetAIModerationPoliciesValidator());

        var result = await handler.HandleAsync(new GetAIModerationPoliciesQuery(
            ModerationAction: " hide ",
            PageNumber: 1,
            PageSize: 6));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalCount);
        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Rule Hide", item.RuleName);
        Assert.Equal("HIDE", item.ModerationAction);

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(new GetAIModerationPoliciesQuery(ModerationAction: "DELETE_ALL")));
    }

    // ==========================================
    // 2. CREATE POLICY TESTS
    // ==========================================

    [Fact]
    public async Task CreatePolicy_WhenUnauthenticated_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser { IsAuthenticated = false, UserId = null };
        var userRepo = new FakeUserAccountRepository();
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();
        var handler = new CreateAIModerationPolicyHandler(policyRepo, userRepo, currentUser, uow, new CreateAIModerationPolicyValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new CreateAIModerationPolicyCommand("Test", "JOB", 80, "FLAG")));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData("", "JOB", 80, "FLAG")] // Empty name
    [InlineData("Valid Name", "", 80, "FLAG")] // Empty scope
    [InlineData("Valid Name", "UNKNOWN_SCOPE", 80, "FLAG")] // Invalid scope
    [InlineData("Valid Name", "COMMENT", 80, "FLAG")]
    [InlineData("Valid Name", "REVIEW", 80, "FLAG")]
    [InlineData("Valid Name", "JOB", -5, "FLAG")] // Negative threshold
    [InlineData("Valid Name", "JOB", 105, "FLAG")] // Threshold > 100
    [InlineData("Valid Name", "JOB", 80.123, "FLAG")] // Threshold > 2 decimal places
    [InlineData("Valid Name", "JOB", 80, "INVALID_ACTION")] // Invalid action
    public async Task CreatePolicy_WhenInvalidInput_ShouldThrowValidationException(
        string name, string scope, decimal threshold, string action)
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();
        var handler = new CreateAIModerationPolicyHandler(policyRepo, userRepo, currentUser, uow, new CreateAIModerationPolicyValidator());

        var command = new CreateAIModerationPolicyCommand(
            RuleName: name,
            RuleScope: scope,
            ConfidenceThreshold: threshold,
            ModerationAction: action,
            IsActive: true
        );

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task CreatePolicy_WhenValid_ShouldPersistAndReturnNewId()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();
        var handler = new CreateAIModerationPolicyHandler(policyRepo, userRepo, currentUser, uow, new CreateAIModerationPolicyValidator());

        var command = new CreateAIModerationPolicyCommand(
            RuleName: "Toxic Language Policy",
            RuleScope: "ALL",
            ConfidenceThreshold: 75.50m,
            ModerationAction: "FLAG",
            IsActive: true
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value > 0);
        Assert.Equal(1, uow.SaveChangesCalls);
        Assert.Single(policyRepo.Rules);

        var savedRule = policyRepo.Rules[0];
        Assert.Equal("Toxic Language Policy", savedRule.RuleName);
        Assert.Equal(ModerationRuleRuleScope.All, savedRule.RuleScope);
        Assert.Equal(75.50m, savedRule.ConfidenceThreshold);
        Assert.Equal(ModerationRuleModerationAction.Flag, savedRule.ModerationAction);
        Assert.True(savedRule.IsActive);
    }

    // ==========================================
    // 3. UPDATE POLICY TESTS
    // ==========================================

    [Fact]
    public async Task UpdatePolicy_WhenNotFound_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateAIModerationPolicyHandler(policyRepo, userRepo, currentUser, uow, new UpdateAIModerationPolicyValidator());

        var command = new UpdateAIModerationPolicyCommand(
            Id: 999,
            RuleName: "Nonexistent Policy",
            RuleScope: "JOB",
            ConfidenceThreshold: 80,
            ModerationAction: "HIDE",
            IsActive: true
        );

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AIModerationPolicyNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task UpdatePolicy_WhenValid_ShouldUpdateEntityAndSaveChanges()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();

        var existing = new ModerationRule
        {
            Id = 10,
            RuleName = "Old Name",
            RuleScope = ModerationRuleRuleScope.Job,
            ConfidenceThreshold = 50.0m,
            ModerationAction = ModerationRuleModerationAction.Flag,
            IsActive = false
        };
        policyRepo.Rules.Add(existing);

        var handler = new UpdateAIModerationPolicyHandler(policyRepo, userRepo, currentUser, uow, new UpdateAIModerationPolicyValidator());

        var command = new UpdateAIModerationPolicyCommand(
            Id: 10,
            RuleName: "New Rule Name",
            RuleScope: "POST",
            ConfidenceThreshold: 95.0m,
            ModerationAction: "PENDING_REVIEW",
            IsActive: true
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCalls);
        Assert.Equal("New Rule Name", existing.RuleName);
        Assert.Equal(ModerationRuleRuleScope.Post, existing.RuleScope);
        Assert.Equal(95.0m, existing.ConfidenceThreshold);
        Assert.Equal(ModerationRuleModerationAction.PendingReview, existing.ModerationAction);
        Assert.True(existing.IsActive);
    }

    // ==========================================
    // 4. UPDATE POLICY STATUS (ENABLE/DISABLE) TESTS
    // ==========================================

    [Fact]
    public async Task UpdatePolicyStatus_WhenNotFound_ShouldThrowAppException()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateAIModerationPolicyStatusHandler(policyRepo, userRepo, currentUser, uow, new UpdateAIModerationPolicyStatusValidator());

        var command = new UpdateAIModerationPolicyStatusCommand(
            Id: 888,
            IsActive: true
        );

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AIModerationPolicyNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task UpdatePolicyStatus_WhenStatusAlreadyMatches_ShouldReturnSuccessWithoutSaving()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();

        var existing = new ModerationRule
        {
            Id = 5,
            RuleName = "Active Rule",
            IsActive = true
        };
        policyRepo.Rules.Add(existing);

        var handler = new UpdateAIModerationPolicyStatusHandler(policyRepo, userRepo, currentUser, uow, new UpdateAIModerationPolicyStatusValidator());

        var command = new UpdateAIModerationPolicyStatusCommand(
            Id: 5,
            IsActive: true // same status
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, uow.SaveChangesCalls); // No save needed
    }

    [Fact]
    public async Task UpdatePolicyStatus_WhenStatusChanges_ShouldUpdateAndSaveChanges()
    {
        var currentUser = new FakeCurrentUser();
        var userRepo = new FakeUserAccountRepository();
        userRepo.AccessMap["admin_user_id"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        var policyRepo = new FakeAIModerationPolicyRepository();
        var uow = new FakeUnitOfWork();

        var existing = new ModerationRule
        {
            Id = 5,
            RuleName = "Active Rule",
            IsActive = true
        };
        policyRepo.Rules.Add(existing);

        var handler = new UpdateAIModerationPolicyStatusHandler(policyRepo, userRepo, currentUser, uow, new UpdateAIModerationPolicyStatusValidator());

        var command = new UpdateAIModerationPolicyStatusCommand(
            Id: 5,
            IsActive: false // Disable it
        );

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCalls);
        Assert.False(existing.IsActive);
    }
}
