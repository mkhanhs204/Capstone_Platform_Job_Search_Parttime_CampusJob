using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.Commands.UpdatePackage;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdatePackageHandlerTests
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
            => Task.FromResult<IReadOnlyList<Package>>(Packages.OrderByDescending(p => p.Id).ToList());

        public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        {
            var trimmed = name.Trim();
            return Task.FromResult(Packages.Any(p => string.Equals(p.Name, trimmed, StringComparison.OrdinalIgnoreCase)));
        }

        public Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default)
        {
            var trimmed = name.Trim();
            return Task.FromResult(Packages.Any(p => p.Id != excludedId && string.Equals(p.Name, trimmed, StringComparison.OrdinalIgnoreCase)));
        }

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
        public bool HasPurchasesResult { get; set; } = false;
        public Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default) => Task.FromResult(HasPurchasesResult);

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
    private readonly UpdatePackageValidator _validator = new();

    private UpdatePackageHandler CreateHandler()
    {
        return new UpdatePackageHandler(
            _packageRepository,
            _userAccountRepository,
            _unitOfWork,
            _currentUser,
            _validator);
    }

    [Fact]
    public async Task HandleAsync_WhenActiveManagerUpdatesValidPackage_ShouldSucceed()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package
        {
            Id = 1,
            Name = "Gói Cơ Bản",
            Price = 200000m,
            NormalPostLimit = 5,
            UrgentPostLimit = 0,
            DurationDays = 15,
            IsActive = true
        });

        var handler = CreateHandler();
        var command = new UpdatePackageCommand(
            Id: 1,
            Name: "Gói Cơ Bản Nâng Cấp",
            Price: 300000m,
            NormalPostLimit: 8,
            UrgentPostLimit: 2,
            DurationDays: 30,
            IsActive: true);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("Gói Cơ Bản Nâng Cấp", result.Value.Name);
        Assert.Equal(300000m, result.Value.Price);
        Assert.Equal(8, result.Value.NormalPostLimit);
        Assert.Equal(2, result.Value.UrgentPostLimit);
        Assert.Equal(30, result.Value.DurationDays);

        var updated = _packageRepository.Packages.First(p => p.Id == 1);
        Assert.Equal("Gói Cơ Bản Nâng Cấp", updated.Name);
        Assert.Equal(300000m, updated.Price);
        Assert.True(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenActiveAdminUpdatesPackage_ShouldSucceed()
    {
        // Arrange
        _currentUser.UserId = "admin-1";
        _currentUser.Role = "ADMIN";
        _userAccountRepository.AccessMap["admin-1"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package
        {
            Id = 2,
            Name = "Gói Thử Nghiệm",
            Price = 50000m,
            NormalPostLimit = 2,
            UrgentPostLimit = 0,
            DurationDays = 7,
            IsActive = true
        });

        var handler = CreateHandler();
        var command = new UpdatePackageCommand(2, "Gói Miễn Phí", 0m, 3, 0, 10, true);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Gói Miễn Phí", result.Value.Name);
        Assert.Equal(0m, result.Value.Price);
    }

    [Fact]
    public async Task HandleAsync_WhenPackageNotFound_ShouldThrowAppException()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        var handler = CreateHandler();
        var command = new UpdatePackageCommand(999, "Gói Không Tồn Tại", 100000m, 5, 1, 30);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageNotFound.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenNewNameConflictsWithAnotherPackage_ShouldThrowAppException()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package { Id = 1, Name = "Gói Cơ Bản", Price = 100000m, NormalPostLimit = 5, DurationDays = 30 });
        _packageRepository.Packages.Add(new Package { Id = 2, Name = "Gói Nâng Cao", Price = 300000m, NormalPostLimit = 15, DurationDays = 30 });

        var handler = CreateHandler();
        // Trying to rename Package 1 to "gói nâng cao" (which belongs to Package 2)
        var command = new UpdatePackageCommand(1, "  gói nâng cao  ", 150000m, 6, 0, 30);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageNameDuplicate.Code, ex.ErrorCode.Code);
        Assert.False(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenSameNameIsKeptForCurrentPackage_ShouldSucceed()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _packageRepository.Packages.Add(new Package { Id = 1, Name = "Gói Cơ Bản", Price = 100000m, NormalPostLimit = 5, DurationDays = 30 });

        var handler = CreateHandler();
        // Keeping name "Gói Cơ Bản", only changing price
        var command = new UpdatePackageCommand(1, "Gói Cơ Bản", 120000m, 5, 0, 30);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(120000m, result.Value.Price);
        Assert.True(_unitOfWork.SavedChanges);
    }

    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_ShouldThrowAppException()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = new UpdatePackageCommand(1, "Gói VIP", 1000000m, 20, 5, 60);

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
        var command = new UpdatePackageCommand(1, "Gói VIP", 1000000m, 20, 5, 60);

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
        var command = new UpdatePackageCommand(1, "Gói VIP", 1000000m, 20, 5, 60);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenManagerAccountIsSuspended_ShouldThrowAppException()
    {
        // Arrange
        _userAccountRepository.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Suspended);
        var handler = CreateHandler();
        var command = new UpdatePackageCommand(1, "Gói VIP", 1000000m, 20, 5, 60);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(0, "Gói Hợp Lệ", 100000, 30, 5, 0)]
    [InlineData(-1, "Gói Hợp Lệ", 100000, 30, 5, 0)]
    [InlineData(1, "", 100000, 30, 5, 0)]
    [InlineData(1, "   ", 100000, 30, 5, 0)]
    [InlineData(1, "Gói Hợp Lệ", -50000, 30, 5, 0)]
    [InlineData(1, "Gói Hợp Lệ", 100000, 0, 5, 0)]
    [InlineData(1, "Gói Hợp Lệ", 100000, -10, 5, 0)]
    [InlineData(1, "Gói Hợp Lệ", 100000, 30, -1, 0)]
    [InlineData(1, "Gói Hợp Lệ", 100000, 30, 0, -2)]
    [InlineData(1, "Gói Hợp Lệ", 100000, 30, 0, 0)]
    public void Validator_WhenInvalidInput_ShouldThrowValidationException(
        long id, string name, decimal price, int durationDays, int normalLimit, int urgentLimit)
    {
        var command = new UpdatePackageCommand(id, name, price, normalLimit, urgentLimit, durationDays);
        Assert.Throws<ValidationException>(() => _validator.Validate(command));
    }

    [Fact]
    public void Validator_WhenNameExceeds255Characters_ShouldThrowValidationException()
    {
        var longName = new string('A', 256);
        var command = new UpdatePackageCommand(1, longName, 100000m, 5, 1, 30);
        Assert.Throws<ValidationException>(() => _validator.Validate(command));
    }
}
