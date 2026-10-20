using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using Xunit;

namespace CampusJob.Application.Tests;

public class ProcessWebhookHandlerTests
{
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

        public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Purchases.Any(p => p.OrderCode == orderCode));
        }

        public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
        {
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
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();
        public readonly List<PaymentEvent> Events = new();

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<Recruiter?>(null);
        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(true);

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
        public Task<PaymentLinkResult> CreatePaymentLinkAsync(
            long orderCode,
            Money amount,
            string description,
            string returnUrl,
            string cancelUrl,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new PaymentLinkResult("", "", ""));
        }

        public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
        {
            return Task.FromResult(signature != "invalid_sig");
        }
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public int CommitCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitCallCount++;
            return Task.CompletedTask;
        }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private readonly FakePackagePurchaseRepository _purchaseRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakePaymentGateway _paymentGateway = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private ProcessWebhookHandler CreateHandler()
    {
        return new ProcessWebhookHandler(_purchaseRepo, _recruiterRepo, _paymentGateway, _unitOfWork);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnFailure_WhenSignatureIsInvalid()
    {
        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(12345, true, null, "{\"code\":\"00\"}", "invalid_sig");

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Contains("signature", result.Error);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnFailure_WhenPurchaseNotFound()
    {
        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(99999, true);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Contains("not found", result.Error);
    }

    [Fact]
    public async Task HandleAsync_ShouldAcknowledgeWithoutDoubleCrediting_WhenAlreadyPaid()
    {
        // Arrange (BR-06 idempotency)
        var purchase = new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 55555,
            RecruiterId = "rec-1",
            Status = PaymentStatus.Paid
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(55555, true);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_recruiterRepo.Ledgers);
        Assert.Equal(0, _unitOfWork.CommitCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldCreditQuotaAndCreateLedger_WhenPaymentVerified()
    {
        // Arrange (BR-03 & BR-05)
        var package = new Package
        {
            Id = 10,
            Name = "Vip Pro",
            NormalPostLimit = 15,
            UrgentPostLimit = 5
        };

        var purchase = new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 88888,
            RecruiterId = "rec-1",
            Status = PaymentStatus.Pending,
            Package = package,
            PackageId = 10
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(88888, true);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(PaymentStatus.Paid, purchase.Status);

        var quota = _recruiterRepo.Quotas["rec-1"];
        Assert.Equal(15, quota.NormalPostsRemaining);
        Assert.Equal(5, quota.UrgentPostsRemaining);

        // 2 ledgers (1 for normal, 1 for urgent)
        Assert.Equal(2, _recruiterRepo.Ledgers.Count);
        var normalLedger = _recruiterRepo.Ledgers.First(l => l.QuotaType == RecruiterQuotaLedgerQuotaType.Normal);
        Assert.Equal(15, normalLedger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.PackagePurchase, normalLedger.Reason);

        var urgentLedger = _recruiterRepo.Ledgers.First(l => l.QuotaType == RecruiterQuotaLedgerQuotaType.Urgent);
        Assert.Equal(5, urgentLedger.QuantityChange);

        // Payment event recorded
        Assert.Single(_recruiterRepo.Events);
        Assert.Equal(1, _unitOfWork.CommitCallCount);
    }
}
