using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Caching;
using CampusJob.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CampusJob.Integration.Tests;

public sealed class UserAccountDetailRepositoryTests
{
    private static readonly string[] ManagedRoles = ["MANAGER", "RECRUITER", "JOBSEEKER"];

    [Fact]
    public async Task RecruiterDetails_ReadCompanyProfileWithoutTrackingOrExposingVerificationData()
    {
        await using var context = await CreateContextAsync();
        var repository = new UserAccountRepository(context);

        var detail = await repository.GetDetailAsync("recruiter", ManagedRoles);

        Assert.NotNull(detail);
        Assert.Equal("recruiter", detail.Username);
        Assert.Equal("RECRUITER", detail.Role);
        Assert.Equal("ACTIVE", detail.AccountStatus);
        Assert.NotNull(detail.RecruiterProfile);
        Assert.Equal("Campus Cafe", detail.RecruiterProfile.CompanyName);
        Assert.Equal("Nguyễn Văn Minh", detail.RecruiterProfile.RepresentativeName);
        Assert.Equal("Cầu Giấy, Hà Nội", detail.RecruiterProfile.CompanyAddress);
        Assert.Null(detail.LastLoginAtUtc);
        var json = JsonSerializer.Serialize(detail);
        Assert.DoesNotContain("CitizenId", json);
        Assert.DoesNotContain("FaceMatchScore", json);
        Assert.DoesNotContain("private-verification-data", json);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, await context.SaveChangesAsync());
    }

    [Fact]
    public async Task Details_RespectRoleScopeAndMissingProfiles()
    {
        await using var context = await CreateContextAsync();
        var repository = new UserAccountRepository(context);

        Assert.Null(await repository.GetDetailAsync("admin", ManagedRoles));
        Assert.Null(await repository.GetDetailAsync("recruiter", ["JOBSEEKER"]));
        Assert.Null(await repository.GetDetailAsync("missing", ManagedRoles));
        var missingProfile = await repository.GetDetailAsync("no-profile", ManagedRoles);
        Assert.NotNull(missingProfile);
        Assert.Null(missingProfile.RecruiterProfile);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SeekerAndManagerDetails_ReturnStoredAccountFieldsWithoutCompanyProfile()
    {
        await using var context = await CreateContextAsync();
        var repository = new UserAccountRepository(context);

        var seeker = await repository.GetDetailAsync("seeker", ManagedRoles);
        Assert.NotNull(seeker);
        Assert.Equal(new DateOnly(2004, 10, 20), seeker.DateOfBirth);
        Assert.Equal("MALE", seeker.Gender);
        Assert.Equal("0987654321", seeker.PhoneNumber);
        Assert.Equal(new DateTime(2026, 10, 1, 9, 42, 0, DateTimeKind.Utc), seeker.EmailVerifiedAtUtc);
        Assert.Null(seeker.RecruiterProfile);
        var manager = await repository.GetDetailAsync("manager", ManagedRoles);
        Assert.NotNull(manager);
        Assert.Equal("MANAGER", manager.Role);
        Assert.Null(manager.RecruiterProfile);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(AccountStatus.Active, false, "PENDING_VERIFICATION")]
    [InlineData(AccountStatus.Active, true, "ACTIVE")]
    [InlineData(AccountStatus.PendingVerification, false, "PENDING_VERIFICATION")]
    [InlineData(AccountStatus.Blocked, false, "BLOCKED")]
    [InlineData(AccountStatus.Suspended, false, "SUSPENDED")]
    [InlineData(AccountStatus.Deactivated, false, "DEACTIVATED")]
    public async Task DetailsAndFilters_AgreeOnVerificationStateWithoutChangingStoredData(
        AccountStatus storedStatus, bool verified, string expected)
    {
        await using var context = await CreateContextAsync();
        var seeker = await context.Users.SingleAsync(user => user.Id == "seeker");
        seeker.AccountStatus = storedStatus;
        seeker.EmailVerifiedAtUtc = verified ? seeker.CreatedAtUtc : null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new UserAccountRepository(context);

        var detail = await repository.GetDetailAsync("seeker", ManagedRoles);
        var all = await repository.GetPageAsync("seeker", ManagedRoles, null, 1, 10);
        var pending = await repository.GetPageAsync("seeker", ManagedRoles, AccountStatus.PendingVerification, 1, 10);
        var active = await repository.GetPageAsync("seeker", ManagedRoles, AccountStatus.Active, 1, 10);

        Assert.Equal(expected, detail!.AccountStatus);
        Assert.Equal(expected, Assert.Single(all.Items).AccountStatus);
        Assert.Equal(expected == "PENDING_VERIFICATION" ? 1 : 0, pending.TotalCount);
        Assert.Equal(expected == "ACTIVE" ? 1 : 0, active.TotalCount);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(storedStatus, (await context.Users.AsNoTracking().SingleAsync(user => user.Id == "seeker")).AccountStatus);
    }

    [Theory]
    [InlineData("seeker", "RECRUITER")]
    [InlineData("recruiter", "JOBSEEKER")]
    [InlineData("seeker", "MANAGER")]
    public async Task RoleChange_PersistsRoleCreatesNeededProfileAndRevokesOldSessions(string userId, string newRole)
    {
        await using var context = await CreateContextAsync();
        var repository = new UserAccountRepository(context);
        var sessions = new RedisAuthSessionService(new RedisCacheService(), new ConfigurationBuilder().Build());
        var now = DateTime.UtcNow;
        var version = await sessions.GetOrCreateUserAuthVersionAsync(userId);
        await sessions.CreateSessionAsync(new AuthSessionData("old-session", userId, "test-hash", "WEB", version,
            now, now.AddHours(1), now));
        Assert.True(await sessions.ValidateRequestSessionAsync("old-session", userId, version));
        var detail = (await repository.GetDetailAsync(userId, ManagedRoles))!;
        var handler = new UpdateUserAccountHandler(repository, new ContextUnitOfWork(context), new AdminCaller(),
            new UpdateUserAccountValidator(), sessions);

        await handler.HandleAsync(new UpdateUserAccountCommand(userId, detail.Username, detail.Email, detail.FullName!,
            detail.PhoneNumber, detail.DateOfBirth, Gender.Male, newRole));
        context.ChangeTracker.Clear();

        var updated = (await repository.GetDetailAsync(userId, ManagedRoles))!;
        Assert.Equal(newRole, updated.Role);
        Assert.Equal(detail.EmailVerifiedAtUtc, updated.EmailVerifiedAtUtc);
        Assert.Equal(detail.AccountStatus, updated.AccountStatus);
        Assert.False(await sessions.ValidateRequestSessionAsync("old-session", userId, version));
        if (newRole == "RECRUITER")
        {
            Assert.NotNull(updated.RecruiterProfile);
            Assert.False((await context.Recruiters.SingleAsync(row => row.Id == userId)).IsVerified);
            Assert.Equal(5, (await context.RecruiterQuotas.SingleAsync(row => row.RecruiterId == userId)).NormalPostsRemaining);
            Assert.Equal(3, (await context.RecruiterQuotas.SingleAsync(row => row.RecruiterId == userId)).UrgentPostsRemaining);
        }
        if (newRole == "JOBSEEKER")
        {
            Assert.Equal(ProfileVisibility.Hidden, (await context.JobSeekers.SingleAsync(row => row.Id == userId)).ProfileVisibility);
            Assert.Equal("Campus Cafe", (await context.Recruiters.SingleAsync(row => row.Id == userId)).CompanyName);
        }
    }

    [Fact]
    public async Task PreparingExistingRoleProfiles_DoesNotDuplicateProfilesOrResetPurchasedQuotas()
    {
        await using var context = await CreateContextAsync();
        context.RecruiterQuotas.Add(new RecruiterQuota { RecruiterId = "recruiter", NormalPostsRemaining = 7, UrgentPostsRemaining = 2 });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new UserAccountRepository(context);

        await repository.EnsureRoleProfileAsync("recruiter", "JOBSEEKER");
        await context.SaveChangesAsync();
        await repository.EnsureRoleProfileAsync("recruiter", "RECRUITER");
        await repository.EnsureRoleProfileAsync("recruiter", "JOBSEEKER");
        await context.SaveChangesAsync();

        Assert.Single(await context.Recruiters.Where(row => row.Id == "recruiter").ToListAsync());
        Assert.Single(await context.JobSeekers.Where(row => row.Id == "recruiter").ToListAsync());
        var quota = Assert.Single(await context.RecruiterQuotas.ToListAsync());
        Assert.Equal(7, quota.NormalPostsRemaining);
        Assert.Equal(2, quota.UrgentPostsRemaining);
    }

    [Theory]
    [InlineData(AccountStatus.Active, true, "BLOCKED")]
    [InlineData(AccountStatus.Suspended, true, "ACTIVE")]
    [InlineData(AccountStatus.Blocked, false, "PENDING_VERIFICATION")]
    [InlineData(AccountStatus.PendingVerification, false, "DEACTIVATED")]
    public async Task StatusChange_PersistsExactSelectedStateAuditsItAndRevokesOldSessions(
        AccountStatus current, bool verified, string requested)
    {
        await using var context = await CreateContextAsync();
        var user = await context.Users.SingleAsync(row => row.Id == "seeker");
        user.AccountStatus = current;
        user.EmailVerifiedAtUtc = verified ? user.CreatedAtUtc : null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new UserAccountRepository(context);
        var previous = (await repository.GetDetailAsync("seeker", ManagedRoles))!.AccountStatus;
        var sessions = new RedisAuthSessionService(new RedisCacheService(), new ConfigurationBuilder().Build());
        var now = DateTime.UtcNow;
        var version = await sessions.GetOrCreateUserAuthVersionAsync("seeker");
        await sessions.CreateSessionAsync(new AuthSessionData("old-session", "seeker", "test-hash", "WEB", version,
            now, now.AddHours(1), now));
        Assert.True(await sessions.ValidateRequestSessionAsync("old-session", "seeker", version));
        var handler = new UpdateUserAccountStatusHandler(repository, new ContextUnitOfWork(context), new AdminCaller(),
            new UpdateUserAccountStatusValidator(), sessions);

        await handler.HandleAsync(new UpdateUserAccountStatusCommand("seeker", requested, "Điều chỉnh trạng thái tài khoản"));
        context.ChangeTracker.Clear();

        Assert.Equal(requested, (await repository.GetDetailAsync("seeker", ManagedRoles))!.AccountStatus);
        var audit = Assert.Single(await context.ModerationActions.ToListAsync());
        Assert.Equal(previous, audit.PreviousStatus);
        Assert.Equal(requested, audit.NewStatus);
        Assert.False(await sessions.ValidateRequestSessionAsync("old-session", "seeker", version));
    }

    [Fact]
    public async Task ModerationSummary_UsesStoredPoliciesContentVerdictsAndBoundedActionHistory()
    {
        await using var context = await CreateContextAsync();
        var now = new DateTime(2026, 10, 30, 10, 0, 0, DateTimeKind.Utc);
        context.ModerationRules.AddRange(
            new ModerationRule { Id = 1, RuleName = "Review jobs", IsActive = true },
            new ModerationRule { Id = 2, RuleName = "Hide comments", IsActive = false },
            new ModerationRule { Id = 3, RuleName = "Flag posts", IsActive = true });
        context.Categories.Add(new Category { Id = 1, Name = "Test" });
        context.Jobs.AddRange(
            new Job { Id = 1, RecruiterId = "recruiter", CategoryId = 1, Salary = 30_000m, AiModerationStatus = JobAiModerationStatus.Flagged, ManagerModerationStatus = JobManagerModerationStatus.Pending, AiConfidenceScore = 95 },
            new Job { Id = 2, RecruiterId = "recruiter", CategoryId = 1, Salary = 30_000m, AiModerationStatus = JobAiModerationStatus.Flagged, ManagerModerationStatus = JobManagerModerationStatus.Approved, AiConfidenceScore = 92 },
            new Job { Id = 3, RecruiterId = "recruiter", CategoryId = 1, Salary = 30_000m, AiModerationStatus = JobAiModerationStatus.Approved },
            new Job { Id = 4, RecruiterId = "recruiter", CategoryId = 1, Salary = 30_000m, AiModerationStatus = JobAiModerationStatus.Flagged, ManagerModerationStatus = JobManagerModerationStatus.Pending, AiConfidenceScore = 75 });
        context.ModerationActions.AddRange(new[]
        {
            (1L, ModerationActionContentType.Job, now.AddDays(-1)),
            (2L, ModerationActionContentType.Comment, now.AddDays(-7)),
            (3L, ModerationActionContentType.Post, now.AddDays(-8)),
            (4L, ModerationActionContentType.Job, now.AddDays(-14)),
            (5L, ModerationActionContentType.User, now),
            (6L, ModerationActionContentType.Review, now.AddDays(1))
        }.Select(row => new ModerationAction { Id = row.Item1, ModeratorId = "admin", TargetId = "1", ContentType = row.Item2,
            CreatedAtUtc = row.Item3, Action = ModerationActionAction.Hide }));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new AIModerationPolicyRepository(context);

        var summary = await repository.GetSummaryAsync(now);

        Assert.Equal(3, summary.TotalPolicies);
        Assert.Equal(2, summary.ActivePolicies);
        Assert.Equal(2, summary.ActionsLast7Days);
        Assert.Equal(2, summary.ActionsPrevious7Days);
        Assert.Equal(3, summary.FlaggedContent);
        Assert.Equal(2, summary.PendingContent);
        Assert.Equal(1, summary.HighConfidencePending);
        Assert.Empty(context.ChangeTracker.Entries());

        var toggle = new UpdateAIModerationPolicyStatusHandler(repository, new UserAccountRepository(context),
            new AdminCaller(), new ContextUnitOfWork(context), new UpdateAIModerationPolicyStatusValidator());
        await toggle.HandleAsync(new UpdateAIModerationPolicyStatusCommand(IsActive: false, Id: 1));
        Assert.False((await context.ModerationRules.AsNoTracking().SingleAsync(rule => rule.Id == 1)).IsActive);
        Assert.Equal(1, (await repository.GetSummaryAsync(now)).ActivePolicies);
    }

    private sealed class AdminCaller : ICurrentUser
    {
        public string? UserId => "admin";
        public string? Email => "admin@test.local";
        public string? Role => "ADMIN";
        public bool IsAuthenticated => true;
    }

    private sealed class ContextUnitOfWork(CampusJobDbContext context) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static async Task<DetailTestDbContext> CreateContextAsync()
    {
        var context = new DetailTestDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        context.Roles.AddRange(new Role { Id = 1, Name = "ADMIN" }, new Role { Id = 2, Name = "MANAGER" },
            new Role { Id = 3, Name = "RECRUITER" }, new Role { Id = 4, Name = "JOBSEEKER" });
        var created = new DateTime(2026, 10, 1, 9, 42, 0, DateTimeKind.Utc);
        context.Users.AddRange(new[] { ("admin", 1L), ("manager", 2L), ("recruiter", 3L), ("no-profile", 3L), ("seeker", 4L) }
            .Select(row => new User
            {
                Id = row.Item1, Username = row.Item1, Email = row.Item1 + "@test.local", RoleId = row.Item2,
                FullName = "Nguyễn Văn Minh", PhoneNumber = "0987654321", DateOfBirth = new DateOnly(2004, 10, 20),
                Gender = Gender.Male, AccountStatus = AccountStatus.Active, EmailVerifiedAtUtc = created,
                CreatedAtUtc = created, UpdatedAtUtc = created.AddDays(4)
            }));
        context.Recruiters.Add(new Recruiter
        {
            Id = "recruiter", CompanyName = "Campus Cafe", CompanyAddress = "Cầu Giấy, Hà Nội",
            CitizenIdEncrypted = "private-verification-data", VerifiedFullName = "private-verification-data"
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        return context;
    }

    private sealed class DetailTestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }
}
