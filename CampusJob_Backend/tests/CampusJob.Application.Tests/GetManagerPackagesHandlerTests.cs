using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackages;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetManagerPackagesHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "manager-1";
        public string? Email { get; set; } = "manager@campusjob.vn";
        public string? Role { get; set; } = "MANAGER";
        public bool IsAuthenticated { get; set; } = true;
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

        public Task<PaginatedResult<UserAccountDto>> GetPageAsync(string? search, string[] allowedRoles, AccountStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaginatedResult<UserAccountDto>(new List<UserAccountDto>(), 0, pageNumber, pageSize));
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) => Task.FromResult<Role?>(null);
        public Task AddAsync(User user, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<UserAccountDetailDto?> GetDetailAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default) => Task.FromResult<UserAccountDetailDto?>(null);
        public Task<User?> GetForUpdateAsync(string userId, string[] allowedRoles, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<bool> ExistsByUsernameExceptUserAsync(string username, string excludedUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByEmailExceptUserAsync(string email, string excludedUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class FakePackageRepository : IPackageRepository
    {
        public readonly List<Package> Packages = new();

        public Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.Where(p => p.IsActive).ToList());

        public Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id && p.IsActive));

        public Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.ToList());

        public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(Package package, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Package package, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task DeleteAsync(Package package, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeUserAccountRepository _userAccountRepo = new();
    private readonly FakePackageRepository _packageRepo = new();

    public GetManagerPackagesHandlerTests()
    {
        _userAccountRepo.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _userAccountRepo.AccessMap["admin-1"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        _userAccountRepo.AccessMap["recruiter-1"] = new UserAccountAccess("RECRUITER", AccountStatus.Active);

        _packageRepo.Packages.Add(new Package
        {
            Id = 1,
            Name = "Active Package",
            Price = 100000m,
            NormalPostLimit = 5,
            UrgentPostLimit = 1,
            DurationDays = 30,
            IsActive = true
        });

        _packageRepo.Packages.Add(new Package
        {
            Id = 2,
            Name = "Inactive Package",
            Price = 200000m,
            NormalPostLimit = 10,
            UrgentPostLimit = 2,
            DurationDays = 60,
            IsActive = false
        });
    }

    [Fact]
    public async Task GetAllPackages_WhenManager_ShouldReturnAllPackagesIncludingInactive()
    {
        var handler = new GetManagerPackagesHandler(_packageRepo, _userAccountRepo, _currentUser);
        var result = await handler.HandleAsync(new GetManagerPackagesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public async Task GetAllPackages_WhenUnauthenticated_ShouldThrowAppException()
    {
        _currentUser.IsAuthenticated = false;
        var handler = new GetManagerPackagesHandler(_packageRepo, _userAccountRepo, _currentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetManagerPackagesQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetAllPackages_WhenRecruiter_ShouldThrowAppException()
    {
        _currentUser.UserId = "recruiter-1";
        var handler = new GetManagerPackagesHandler(_packageRepo, _userAccountRepo, _currentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetManagerPackagesQuery()));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetPackageDetail_WhenExists_ShouldReturnDetail()
    {
        var handler = new GetManagerPackageDetailHandler(_packageRepo, _userAccountRepo, _currentUser);
        var result = await handler.HandleAsync(new GetManagerPackageDetailQuery(2));

        Assert.True(result.IsSuccess);
        Assert.Equal("Inactive Package", result.Value.Name);
        Assert.False(result.Value.IsActive);
    }

    [Fact]
    public async Task GetPackageDetail_WhenNotFound_ShouldThrowAppException()
    {
        var handler = new GetManagerPackageDetailHandler(_packageRepo, _userAccountRepo, _currentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetManagerPackageDetailQuery(999)));
        Assert.Equal(ErrorCode.PackageNotFound.Code, ex.ErrorCode.Code);
    }
}
