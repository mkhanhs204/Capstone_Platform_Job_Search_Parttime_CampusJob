using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class GetTransactionHistoryHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "rec-1";
        public string? Email { get; set; } = "recruiter@campusjob.vn";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private class FakePackagePurchaseRepository : IPackagePurchaseRepository
    {
        public readonly List<RecruiterPackagePurchase> Purchases = new();

        public Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(Purchases.FirstOrDefault(p => p.Id == id));
        public Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default) => Task.FromResult(Purchases.FirstOrDefault(p => p.OrderCode == orderCode));
        public Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Purchases.Where(p => p.RecruiterId == recruiterId).ToList());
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

        public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default) => Task.FromResult(Purchases.Any(p => p.OrderCode == orderCode));
        public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) { Purchases.Add(purchase); return Task.CompletedTask; }
        public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<PaginatedResult<ManagerTransactionItemDto>> GetManagerTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaginatedResult<ManagerTransactionItemDto>(new List<ManagerTransactionItemDto>(), 0, pageNumber, pageSize));

        public Task<TransactionSummaryDto> GetTransactionSummaryAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(new TransactionSummaryDto(0, 0, 0, 0, 0));

        public Task<IReadOnlyList<ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
            string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ManagerTransactionItemDto>>(new List<ManagerTransactionItemDto>());
    }

    private class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly HashSet<string> ExistingRecruiterIds = new();

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(ExistingRecruiterIds.Contains(id) ? new Recruiter { Id = id } : null);
        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(ExistingRecruiterIds.Contains(id));
        public Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<RecruiterQuota?>(null);
        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(new List<RecruiterQuotaLedger>());
        public Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaginatedResult<RecruiterQuotaLedger>(new List<RecruiterQuotaLedger>(), 0, pageNumber, pageSize));
        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default) => Task.FromResult<PaymentEvent?>(null);
        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private readonly FakePackagePurchaseRepository _purchaseRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakeCurrentUser _currentUser = new();

    private GetTransactionHistoryHandler CreateHandler() => new(_purchaseRepo, _recruiterRepo, _currentUser);

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenRecruiterNotFound()
    {
        _currentUser.UserId = "unknown-recruiter";
        var handler = CreateHandler();
        var query = new GetTransactionHistoryQuery();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.RecruiterNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnFilteredTransactions_WhenFiltersApplied()
    {
        _currentUser.UserId = "rec-1";
        _recruiterRepo.ExistingRecruiterIds.Add("rec-1");

        var pkg = new Package { Id = 1, Name = "Basic Package", NormalPostLimit = 5, UrgentPostLimit = 1, DurationDays = 14 };

        _purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 1,
            RecruiterId = "rec-1",
            PackageId = 1,
            Package = pkg,
            OrderCode = 111,
            PricePaid = 100000,
            Status = PaymentStatus.Paid,
            PurchasedAtUtc = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc)
        });

        _purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 2,
            RecruiterId = "rec-1",
            PackageId = 1,
            Package = pkg,
            OrderCode = 222,
            PricePaid = 100000,
            Status = PaymentStatus.Pending,
            PurchasedAtUtc = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        var handler = CreateHandler();

        // Query with status filter = Paid
        var query = new GetTransactionHistoryQuery(Status: PaymentStatus.Paid);
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(111, result.Value.Items.First().OrderCode);
        Assert.Equal("PAID", result.Value.Items.First().Status);
    }
}
