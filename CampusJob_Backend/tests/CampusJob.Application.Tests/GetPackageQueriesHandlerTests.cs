using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetPackageQueriesHandlerTests
{
    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter-1";
        public string? Email { get; set; } = "recruiter1@campusjob.vn";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakePackageRepository : IPackageRepository
    {
        public readonly List<Package> Packages = new();

        public Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.Where(p => p.IsActive).OrderBy(p => p.Price).ToList());

        public Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id && p.IsActive));

        public Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Package>>(Packages.ToList());

        public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddAsync(Package package, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task UpdateAsync(Package package, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteAsync(Package package, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakePackagePurchaseRepository : IPackagePurchaseRepository
    {
        public readonly List<RecruiterPackagePurchase> Purchases = new();

        public Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(Purchases.FirstOrDefault(p => p.Id == id));

        public Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
            => Task.FromResult(Purchases.FirstOrDefault(p => p.OrderCode == orderCode));

        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Purchases.Where(p => p.RecruiterId == recruiterId).ToList());

        public Task<PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(string recruiterId, PaymentStatus? status = null, DateTime? fromDateUtc = null, DateTime? toDateUtc = null, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(string recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<PaginatedResult<ManagerTransactionItemDto>> GetManagerTransactionsAsync(string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<TransactionSummaryDto> GetTransactionSummaryAsync(string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<IReadOnlyList<ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    [Fact]
    public async Task GetPackages_ReturnsOnlyActivePackagesOrderedByPrice()
    {
        var repo = new FakePackageRepository();
        repo.Packages.AddRange(new[]
        {
            new Package { Id = 1, Name = "Gói VIP", Description = "Gói cao cấp", Price = 500000m, NormalPostLimit = 20, UrgentPostLimit = 5, IsActive = true },
            new Package { Id = 2, Name = "Gói Ẩn", Description = "Ngừng bán", Price = 50000m, NormalPostLimit = 2, UrgentPostLimit = 0, IsActive = false },
            new Package { Id = 3, Name = "Gói Cơ Bản", Description = "Gói khởi đầu", Price = 100000m, NormalPostLimit = 5, UrgentPostLimit = 1, IsActive = true }
        });

        var handler = new GetPackagesHandler(repo);
        var result = await handler.HandleAsync(new GetPackagesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Gói Cơ Bản", result.Value[0].Name);
        Assert.Equal("Gói VIP", result.Value[1].Name);
    }

    [Fact]
    public async Task GetPackageDetail_WhenActivePackageExists_ReturnsPackageDto()
    {
        var repo = new FakePackageRepository();
        repo.Packages.Add(new Package
        {
            Id = 10,
            Name = "Gói Tiêu Chuẩn",
            Description = "10 tin thường + 2 tin gấp",
            Price = 200000m,
            NormalPostLimit = 10,
            UrgentPostLimit = 2,
            IsActive = true
        });

        var handler = new GetPackageDetailHandler(repo);
        var result = await handler.HandleAsync(new GetPackageDetailQuery(10));

        Assert.True(result.IsSuccess);
        Assert.Equal(10, result.Value.Id);
        Assert.Equal("Gói Tiêu Chuẩn", result.Value.Name);
        Assert.Equal(200000m, result.Value.Price);
    }

    [Fact]
    public async Task GetPackageDetail_WhenPackageMissingOrInactive_ThrowsPackageNotFound()
    {
        var repo = new FakePackageRepository();
        repo.Packages.Add(new Package { Id = 10, Name = "Gói Ẩn", Price = 100000m, IsActive = false });

        var handler = new GetPackageDetailHandler(repo);

        var result = await handler.HandleAsync(new GetPackageDetailQuery(10));
        Assert.True(result.IsFailure);
        Assert.Contains("not found", result.Error);
    }

    private static RecruiterPackagePurchase CreateSamplePurchase() => new()
    {
        Id = 101,
        OrderCode = 2026111001,
        RecruiterId = "recruiter-1",
        PackageId = 5,
        PricePaid = 300000m,
        Status = PaymentStatus.Paid,
        PurchasedAtUtc = new DateTime(2026, 11, 10, 8, 30, 0, DateTimeKind.Utc),
        Package = new Package
        {
            Id = 5,
            Name = "Gói Doanh Nghiệp",
            NormalPostLimit = 15,
            UrgentPostLimit = 3
        },
        Recruiter = new Recruiter
        {
            Id = "recruiter-1",
            CompanyName = "Công ty TNHH Phần mềm Sao Việt",
            CompanyAddress = "Cầu Giấy, Hà Nội",
            User = new User
            {
                Id = "recruiter-1",
                FullName = "Trần Minh Quân",
                Email = "hr@saoviet.vn",
                PhoneNumber = "0912345678"
            }
        }
    };

    [Fact]
    public async Task GetPackagePurchaseDetail_WhenRecruiterViewsOwnPurchase_ReturnsDetail()
    {
        var repo = new FakePackagePurchaseRepository();
        repo.Purchases.Add(CreateSamplePurchase());
        var currentUser = new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new GetPackagePurchaseDetailHandler(repo, currentUser);

        var result = await handler.HandleAsync(new GetPackagePurchaseDetailQuery(101));

        Assert.True(result.IsSuccess);
        Assert.Equal(101, result.Value.Id);
        Assert.Equal(2026111001, result.Value.OrderCode);
        Assert.Equal("recruiter-1", result.Value.RecruiterId);
        Assert.Equal("Gói Doanh Nghiệp", result.Value.PackageName);
        Assert.Equal("PAID", result.Value.Status);
    }

    [Fact]
    public async Task GetPackagePurchaseDetail_WhenManagerViewsAnyPurchase_ReturnsDetail()
    {
        var repo = new FakePackagePurchaseRepository();
        repo.Purchases.Add(CreateSamplePurchase());
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var handler = new GetPackagePurchaseDetailHandler(repo, currentUser);

        var result = await handler.HandleAsync(new GetPackagePurchaseDetailQuery(101));

        Assert.True(result.IsSuccess);
        Assert.Equal("recruiter-1", result.Value.RecruiterId);
    }

    [Fact]
    public async Task GetPackagePurchaseDetail_WhenRecruiterViewsOtherRecruiterPurchase_ThrowsInsufficientPermissions()
    {
        var repo = new FakePackagePurchaseRepository();
        repo.Purchases.Add(CreateSamplePurchase());
        var currentUser = new FakeCurrentUser { UserId = "recruiter-other", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new GetPackagePurchaseDetailHandler(repo, currentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetPackagePurchaseDetailQuery(101)));

        Assert.Equal(ErrorCode.PaymentOwnershipRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task GetPackagePurchaseDetail_WhenPurchaseDoesNotExist_ThrowsPaymentOrderNotFound()
    {
        var repo = new FakePackagePurchaseRepository();
        var currentUser = new FakeCurrentUser { UserId = "manager-1", Role = "MANAGER", IsAuthenticated = true };
        var handler = new GetPackagePurchaseDetailHandler(repo, currentUser);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetPackagePurchaseDetailQuery(999)));

        Assert.Equal(ErrorCode.PackagePurchaseNotFound, ex.ErrorCode);
    }
}
