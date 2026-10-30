using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;
using CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System.Text;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetManagerTransactionsHandlerTests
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

    private class FakePackagePurchaseRepository : IPackagePurchaseRepository
    {
        public readonly List<ManagerTransactionItemDto> Transactions = new();
        public TransactionSummaryDto Summary = new(1000000m, 5, 2, 1, 8);

        public Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<RecruiterPackagePurchase?>(null);
        public Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default) => Task.FromResult<RecruiterPackagePurchase?>(null);
        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(new List<RecruiterPackagePurchase>());
        public Task<PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult(new PaginatedResult<RecruiterPackagePurchase>(new List<RecruiterPackagePurchase>(), 0, pageNumber, pageSize));
        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(string recruiterId, PaymentStatus? status = null, DateTime? fromDateUtc = null, DateTime? toDateUtc = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(new List<RecruiterPackagePurchase>());
        public Task<PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(string recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult(new PaginatedResult<RecruiterPackagePurchase>(new List<RecruiterPackagePurchase>(), 0, pageNumber, pageSize));
        public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<PaginatedResult<ManagerTransactionItemDto>> GetManagerTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var total = Transactions.Count;
            var items = Transactions.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult(new PaginatedResult<ManagerTransactionItemDto>(items, total, pageNumber, pageSize));
        }

        public Task<TransactionSummaryDto> GetTransactionSummaryAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Summary);
        }

        public Task<IReadOnlyList<ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ManagerTransactionItemDto>>(Transactions.ToList());
        }
    }

    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeUserAccountRepository _userAccountRepo = new();
    private readonly FakePackagePurchaseRepository _purchaseRepo = new();
    private readonly GetManagerTransactionsValidator _validator = new();

    public GetManagerTransactionsHandlerTests()
    {
        _userAccountRepo.AccessMap["manager-1"] = new UserAccountAccess("MANAGER", AccountStatus.Active);
        _userAccountRepo.AccessMap["admin-1"] = new UserAccountAccess("ADMIN", AccountStatus.Active);
        _userAccountRepo.AccessMap["recruiter-1"] = new UserAccountAccess("RECRUITER", AccountStatus.Active);
        _userAccountRepo.AccessMap["inactive-manager"] = new UserAccountAccess("MANAGER", AccountStatus.Suspended);

        _purchaseRepo.Transactions.Add(new ManagerTransactionItemDto(
            1, 10001, "rec-1", "Công ty ABC", 1, "Gói Chuẩn", 299000, "PAID", 10, 2, 30, DateTime.UtcNow
        ));
        _purchaseRepo.Transactions.Add(new ManagerTransactionItemDto(
            2, 10002, "rec-2", "Công ty XYZ", 2, "Gói VIP", 599000, "PENDING", 25, 5, 60, DateTime.UtcNow
        ));
    }

    [Fact]
    public async Task HandleAsync_WhenUserNotAuthenticated_ThrowsAppException()
    {
        _currentUser.IsAuthenticated = false;
        var handler = new GetManagerTransactionsHandler(_purchaseRepo, _userAccountRepo, _currentUser, _validator);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetManagerTransactionsQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenUserNotActive_ThrowsAppException()
    {
        _currentUser.UserId = "inactive-manager";
        var handler = new GetManagerTransactionsHandler(_purchaseRepo, _userAccountRepo, _currentUser, _validator);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetManagerTransactionsQuery()));
        Assert.Equal(ErrorCode.AccountBlockedOrInactive.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenUserRoleIsRecruiter_ThrowsAppException()
    {
        _currentUser.UserId = "recruiter-1";
        var handler = new GetManagerTransactionsHandler(_purchaseRepo, _userAccountRepo, _currentUser, _validator);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetManagerTransactionsQuery()));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenUserIsManager_ReturnsTransactionsAndSummary()
    {
        _currentUser.UserId = "manager-1";
        var handler = new GetManagerTransactionsHandler(_purchaseRepo, _userAccountRepo, _currentUser, _validator);

        var query = new GetManagerTransactionsQuery(PageNumber: 1, PageSize: 10);
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Summary);
        Assert.Equal(1000000m, result.Value.Summary.TotalRevenue);
        Assert.Equal(2, result.Value.Transactions.TotalCount);
        Assert.Equal(2, result.Value.Transactions.Items.Count);
    }

    [Fact]
    public async Task HandleAsync_WhenUserIsAdmin_ReturnsTransactionsAndSummary()
    {
        _currentUser.UserId = "admin-1";
        var handler = new GetManagerTransactionsHandler(_purchaseRepo, _userAccountRepo, _currentUser, _validator);

        var query = new GetManagerTransactionsQuery(PageNumber: 1, PageSize: 10);
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Transactions.TotalCount);
    }

    [Fact]
    public void Validator_WhenPageNumberLessThan1_ThrowsValidationException()
    {
        var query = new GetManagerTransactionsQuery(PageNumber: 0);
        Assert.Throws<ValidationException>(() => _validator.Validate(query));
    }

    [Fact]
    public void Validator_WhenFromDateGreaterThanToDate_ThrowsValidationException()
    {
        var query = new GetManagerTransactionsQuery(
            FromDateUtc: new DateTime(2026, 10, 20),
            ToDateUtc: new DateTime(2026, 10, 10)
        );
        Assert.Throws<ValidationException>(() => _validator.Validate(query));
    }

    [Fact]
    public async Task ExportCsv_WhenUserIsManager_ReturnsValidCsvBytes()
    {
        _currentUser.UserId = "manager-1";
        var handler = new ExportTransactionsCsvHandler(_purchaseRepo, _userAccountRepo, _currentUser);

        var query = new ExportTransactionsCsvQuery();
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value);

        var csvString = Encoding.UTF8.GetString(result.Value);
        Assert.Contains("Mã đơn hàng", csvString);
        Assert.Contains("Công ty ABC", csvString);
        Assert.Contains("Công ty XYZ", csvString);
    }

    [Fact]
    public async Task ExportCsv_WhenUserIsRecruiter_ThrowsAppException()
    {
        _currentUser.UserId = "recruiter-1";
        var handler = new ExportTransactionsCsvHandler(_purchaseRepo, _userAccountRepo, _currentUser);

        var query = new ExportTransactionsCsvQuery();
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.ManagerAccessRequired.Code, ex.ErrorCode.Code);
    }
}
