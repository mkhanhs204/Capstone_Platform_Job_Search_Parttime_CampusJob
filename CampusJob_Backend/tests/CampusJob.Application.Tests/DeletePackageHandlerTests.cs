using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.Commands.DeletePackage;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class DeletePackageHandlerTests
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
        public bool HasPurchasesResult { get; set; } = false;

        public Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.Where(p => p.IsActive).ToList());

        public Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id && p.IsActive));

        public Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.OrderByDescending(p => p.Id).ToList());

        public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.Any(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.Any(p => p.Id != excludedId && string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default)
            => Task.FromResult(HasPurchasesResult);

        public Task AddAsync(Package package, CancellationToken cancellationToken = default)
        {
            Packages.Add(package);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Package package, CancellationToken cancellationToken = default)
        {
            var idx = Packages.FindIndex(p => p.Id == package.Id);
            if (idx >= 0) Packages[idx] = package;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Package package, CancellationToken cancellationToken = default)
        {
            Packages.RemoveAll(p => p.Id == package.Id);
            return Task.CompletedTask;
        }
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public bool SavedChanges { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SavedChanges = true;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeUserAccountRepository _userAccountRepository = new();
    private readonly FakePackageRepository _packageRepository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly DeletePackageValidator _validator = new();

    private DeletePackageHandler CreateHandler()
    {
        return new DeletePackageHandler(
            _packageRepository,
            _userAccountRepository,
            _unitOfWork,
            _currentUser,
            _validator);
    }

    [Fact]
    public async Task HandleAsync_WhenActiveManagerDeletesUnpurchasedPackage_ShouldSucceed()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package
        {
            Id = 1,
            Name = "Gói Thử Nghiệm",
            Price = 100000m,
            NormalPostLimit = 5,
            UrgentPostLimit = 0,
            DurationDays = 15,
            IsActive = true
        });
        _packageRepository.HasPurchasesResult = false;

        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_packageRepository.Packages);
        Assert.True(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenActiveAdminDeletesUnpurchasedPackage_ShouldSucceed()
    {
        // Arrange
        _currentUser.UserId = "admin-1";
        _currentUser.Role = "ADMIN";
        _userAccountRepository.AccessMap["admin-1"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package { Id = 2, Name = "Gói Thử", Price = 50000m });
        _packageRepository.HasPurchasesResult = false;

        var handler = CreateHandler();
        var command = new DeletePackageCommand(2);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_packageRepository.Packages);
        Assert.True(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenPackageHasPurchases_ShouldThrowAppException()
    {
        // Arrange - Package was purchased by at least 1 recruiter
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package { Id = 1, Name = "Gói Đã Bán", Price = 200000m });
        _packageRepository.HasPurchasesResult = true;

        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageHasPurchasesCannotDelete.Code, ex.ErrorCode.Code);
        Assert.Single(_packageRepository.Packages);
        Assert.False(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenPackageNotFound_ShouldThrowAppException()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        var handler = CreateHandler();
        var command = new DeletePackageCommand(999);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageNotFound.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_ShouldThrowAppException()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenCallerIsRecruiter_ShouldThrowAppException()
    {
        // Arrange
        _currentUser.UserId = "recruiter-1";
        _currentUser.Role = "RECRUITER";
        _userAccountRepository.AccessMap["recruiter-1"] = new UserAccountAccess("RECRUITER", AccountStatus.Active);
        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenCallerIsJobSeeker_ShouldThrowAppException()
    {
        // Arrange
        _currentUser.UserId = "seeker-1";
        _currentUser.Role = "JOBSEEKER";
        _userAccountRepository.AccessMap["seeker-1"] = new UserAccountAccess("JOBSEEKER", AccountStatus.Active);
        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenManagerIsSuspended_ShouldThrowAppException()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Suspended);
        var handler = CreateHandler();
        var command = new DeletePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validator_WhenIdIsZeroOrNegative_ShouldThrowValidationException(long id)
    {
        var command = new DeletePackageCommand(id);
        Assert.Throws<ValidationException>(() => _validator.Validate(command));
    }
}
