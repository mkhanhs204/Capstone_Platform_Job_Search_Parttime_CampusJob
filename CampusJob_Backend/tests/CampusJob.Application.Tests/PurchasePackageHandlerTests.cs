using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using Xunit;

namespace CampusJob.Application.Tests;

public class PurchasePackageHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter-1";
        public string? Email { get; set; } = "recruiter@campusjob.vn";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private class FakePackageRepository : IPackageRepository
    {
        public readonly List<Package> Packages = new();

        public Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Package>>(Packages.Where(p => p.IsActive).ToList());
        }

        public Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));
        }

        public Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));
        }

        public Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Package>>(Packages.OrderByDescending(p => p.Id).ToList());
        }

        public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Packages.Any(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)));
        }

        public Task AddAsync(Package package, CancellationToken cancellationToken = default)
        {
            Packages.Add(package);
            return Task.CompletedTask;
        }
        public Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Packages.FirstOrDefault(p => p.Id == id));
        }

        public Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Packages.Any(p => p.Id != excludedId && string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)));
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

    private class FakePackagePurchaseRepository : IPackagePurchaseRepository
    {
        public readonly List<RecruiterPackagePurchase> Purchases = new();

        public Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Purchases.FirstOrDefault(p => p.Id == id));
        }

        public Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Purchases.FirstOrDefault(p => p.OrderCode == orderCode));
        }

        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Purchases.Where(p => p.RecruiterId == recruiterId).ToList());
        }

        public Task<PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var list = Purchases.Where(p => p.RecruiterId == recruiterId).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterPackagePurchase>(list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(), list.Count, pageNumber, pageSize));
        }

        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
            string recruiterId,
            PaymentStatus? status = null,
            DateTime? fromDateUtc = null,
            DateTime? toDateUtc = null,
            CancellationToken cancellationToken = default)
        {
            var q = Purchases.Where(p => p.RecruiterId == recruiterId);
            if (status.HasValue) q = q.Where(p => p.Status == status.Value);
            if (fromDateUtc.HasValue) q = q.Where(p => p.PurchasedAtUtc >= fromDateUtc.Value);
            if (toDateUtc.HasValue) q = q.Where(p => p.PurchasedAtUtc <= toDateUtc.Value);
            return Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(q.OrderByDescending(p => p.PurchasedAtUtc).ToList());
        }

        public Task<PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
            string recruiterId,
            PaymentStatus? status,
            DateTime? fromDateUtc,
            DateTime? toDateUtc,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var q = Purchases.Where(p => p.RecruiterId == recruiterId);
            if (status.HasValue) q = q.Where(p => p.Status == status.Value);
            if (fromDateUtc.HasValue) q = q.Where(p => p.PurchasedAtUtc >= fromDateUtc.Value);
            if (toDateUtc.HasValue) q = q.Where(p => p.PurchasedAtUtc <= toDateUtc.Value);
            var list = q.OrderByDescending(p => p.PurchasedAtUtc).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterPackagePurchase>(list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(), list.Count, pageNumber, pageSize));
        }

        public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Purchases.Any(p => p.OrderCode == orderCode));
        }

        public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
        {
            purchase.Id = Purchases.Count + 1;
            Purchases.Add(purchase);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
        public Task<CampusJob.Application.Common.Models.PaginatedResult<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>> GetManagerTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new CampusJob.Application.Common.Models.PaginatedResult<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>(new List<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>(), 0, pageNumber, pageSize));

        public Task<CampusJob.Application.Features.Payments.DTOs.TransactionSummaryDto> GetTransactionSummaryAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(new CampusJob.Application.Features.Payments.DTOs.TransactionSummaryDto(0, 0, 0, 0, 0));

        public Task<IReadOnlyList<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>>(new List<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>());
    }

    private class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly HashSet<string> ExistingRecruiterIds = new();
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();
        public readonly List<PaymentEvent> Events = new();

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ExistingRecruiterIds.Contains(id) ? new Recruiter { Id = id } : null);
        }

        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ExistingRecruiterIds.Contains(id));
        }

        public Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            Quotas.TryGetValue(recruiterId, out var q);
            return Task.FromResult(q);
        }

        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
        {
            Ledgers.Add(ledger);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(Ledgers.Where(l => l.RecruiterId == recruiterId).ToList());
        }

        public Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var list = Ledgers.Where(l => l.RecruiterId == recruiterId).OrderByDescending(l => l.CreatedAtUtc).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterQuotaLedger>(list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(), list.Count, pageNumber, pageSize));
        }

        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Events.FirstOrDefault(e => e.ProviderEventId == providerEventId));
        }

        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(paymentEvent);
            return Task.CompletedTask;
        }
    }

    private class FakePaymentGateway : IPaymentGateway
    {
        public string? LastReturnUrl { get; private set; }
        public string? LastCancelUrl { get; private set; }

        public Task<PaymentLinkResult> CreatePaymentLinkAsync(
            long orderCode,
            Money amount,
            string description,
            string returnUrl,
            string cancelUrl,
            CancellationToken cancellationToken = default)
        {
            LastReturnUrl = returnUrl;
            LastCancelUrl = cancelUrl;
            return Task.FromResult(new PaymentLinkResult(
                CheckoutUrl: $"https://checkout.test/{orderCode}",
                OrderCode: orderCode.ToString(),
                QrCode: $"qr://{orderCode}"));
        }

        public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
        {
            return Task.FromResult(signature != "invalid");
        }
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public bool InTransaction { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = true;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = false;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            InTransaction = false;
            return Task.CompletedTask;
        }
    }

    private readonly FakePackageRepository _packageRepo = new();
    private readonly FakePackagePurchaseRepository _purchaseRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakePaymentGateway _paymentGateway = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeCurrentUser _currentUser = new();
    private readonly PurchasePackageValidator _validator = new();

    private PurchasePackageHandler CreateHandler()
    {
        return new PurchasePackageHandler(
            _packageRepo,
            _purchaseRepo,
            _recruiterRepo,
            _paymentGateway,
            _unitOfWork,
            _currentUser,
            _validator,
            new PaymentRedirectOptions { WebBaseUrl = "https://web.example.test/" });
    }

    [Fact]
    public async Task HandleAsync_ShouldUseConfiguredWebAddress_WhenClientSendsNoRedirectUrls()
    {
        _recruiterRepo.ExistingRecruiterIds.Add("recruiter-1");
        _packageRepo.Packages.Add(new Package { Id = 1, Name = "Standard Package", Price = 299000, IsActive = true });

        await CreateHandler().HandleAsync(new PurchasePackageCommand(1));

        Assert.Equal("https://web.example.test/r/packages?status=success", _paymentGateway.LastReturnUrl);
        Assert.Equal("https://web.example.test/r/packages?status=cancel", _paymentGateway.LastCancelUrl);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenRecruiterDoesNotExist()
    {
        // Arrange
        _currentUser.UserId = "recruiter-none";
        var handler = CreateHandler();
        var command = new PurchasePackageCommand(1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.RecruiterNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPackageDoesNotExist()
    {
        // Arrange
        _recruiterRepo.ExistingRecruiterIds.Add("recruiter-1");
        var handler = CreateHandler();
        var command = new PurchasePackageCommand(999);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPackageIsInactive()
    {
        // Arrange
        _recruiterRepo.ExistingRecruiterIds.Add("recruiter-1");
        _packageRepo.Packages.Add(new Package
        {
            Id = 2,
            Name = "Expired Trial",
            Price = 100000,
            IsActive = false
        });
        var handler = CreateHandler();
        var command = new PurchasePackageCommand(2);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PackageInactive.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldCreatePendingPurchaseAndReturnCheckoutInfo_WhenValid()
    {
        // Arrange
        _recruiterRepo.ExistingRecruiterIds.Add("recruiter-1");
        _packageRepo.Packages.Add(new Package
        {
            Id = 1,
            Name = "Standard Package",
            Price = 299000,
            NormalPostLimit = 10,
            UrgentPostLimit = 2,

            IsActive = true
        });

        var handler = CreateHandler();
        var command = new PurchasePackageCommand(
            PackageId: 1,
            ReturnUrl: "https://campusjob.vn/done",
            CancelUrl: "https://campusjob.vn/cancel");

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal("recruiter-1", dto.RecruiterId);
        Assert.Equal(1, dto.PackageId);
        Assert.Equal("Standard Package", dto.PackageName);
        Assert.Equal(299000, dto.PricePaid);
        Assert.Equal("PENDING", dto.Status);
        Assert.True(dto.OrderCode > 0);
        Assert.Contains(dto.OrderCode.ToString(), dto.CheckoutUrl);
        Assert.Equal(10, dto.NormalPostLimit);
        Assert.Equal(2, dto.UrgentPostLimit);


        // Check persistence
        Assert.Single(_purchaseRepo.Purchases);
        var purchase = _purchaseRepo.Purchases.First();
        Assert.Equal(PaymentStatus.Pending, purchase.Status);
        Assert.Equal(299000, purchase.PricePaid);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
    }
}
