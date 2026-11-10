using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using Xunit;

namespace CampusJob.Application.Tests;

public class PaymentStatusCancelAndQuotaHandlerTests
{
    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter-1";
        public string? Email { get; set; } = "recruiter1@campusjob.vn";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }
        public int CommitCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitCalls++;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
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

    private sealed class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly HashSet<string> ExistingRecruiterIds = new();
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();
        public readonly List<PaymentEvent> Events = new();

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingRecruiterIds.Contains(id) ? new Recruiter { Id = id, CompanyName = "Test Co" } : null);

        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
            => Task.FromResult(ExistingRecruiterIds.Contains(id));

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
            => Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(Ledgers.Where(l => l.RecruiterId == recruiterId).OrderByDescending(l => l.CreatedAtUtc).ToList());

        public Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var filtered = Ledgers.Where(l => l.RecruiterId == recruiterId).OrderByDescending(l => l.CreatedAtUtc).ToList();
            var items = filtered.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterQuotaLedger>(items, filtered.Count, pageNumber, pageSize));
        }

        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default)
            => Task.FromResult(Events.FirstOrDefault(e => e.ProviderEventId == providerEventId));

        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(paymentEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePaymentGateway : IPaymentGateway
    {
        public List<(long OrderCode, string? Reason)> CancelledOrders { get; } = new();
        public ProviderPaymentStatusResult? StatusResult { get; set; }

        public Task<PaymentLinkResult> CreatePaymentLinkAsync(long orderCode, Money amount, string description, string returnUrl, string cancelUrl, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaymentLinkResult("https://payos.vn/checkout", orderCode.ToString(), "qr"));

        public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
            => Task.FromResult(signature != "invalid");

        public Task<bool> CancelPaymentLinkAsync(long orderCode, string? cancellationReason = null, CancellationToken cancellationToken = default)
        {
            CancelledOrders.Add((orderCode, cancellationReason));
            return Task.FromResult(true);
        }

        public Task<ProviderPaymentStatusResult?> GetPaymentLinkStatusAsync(long orderCode, CancellationToken cancellationToken = default)
            => Task.FromResult(StatusResult);
    }

    private sealed class NoOpEmailSender : IEmailSender
    {
        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendPaymentBillEmailAsync(PaymentBillEmailModel bill, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task CancelPayment_WhenPendingAndOwnedByRecruiter_CancelsOrderAndCallsGateway()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        var purchase = new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 55501,
            RecruiterId = "recruiter-1",
            PackageId = 2,
            PricePaid = 150000m,
            Status = PaymentStatus.Pending
        };
        purchaseRepo.Purchases.Add(purchase);

        var gateway = new FakePaymentGateway();
        var uow = new FakeUnitOfWork();
        var currentUser = new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new CancelPaymentHandler(purchaseRepo, uow, currentUser, new CancelPaymentValidator(), gateway);

        var result = await handler.HandleAsync(new CancelPaymentCommand(55501));

        Assert.True(result.IsSuccess);
        Assert.Equal(PaymentStatus.Cancelled, purchase.Status);
        Assert.Equal(1, uow.SaveChangesCalls);
        Assert.Single(gateway.CancelledOrders);
        Assert.Equal(55501, gateway.CancelledOrders[0].OrderCode);
    }

    [Fact]
    public async Task CancelPayment_WhenAlreadyPaid_ThrowsPaymentAlreadyProcessed()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 55502,
            RecruiterId = "recruiter-1",
            Status = PaymentStatus.Paid
        });

        var handler = new CancelPaymentHandler(
            purchaseRepo,
            new FakeUnitOfWork(),
            new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true },
            new CancelPaymentValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new CancelPaymentCommand(55502)));

        Assert.Equal(ErrorCode.PaymentAlreadyCompleted, ex.ErrorCode);
    }

    [Fact]
    public async Task CancelPayment_WhenAlreadyCancelled_IsIdempotentAndReturnsSuccess()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 55503,
            RecruiterId = "recruiter-1",
            Status = PaymentStatus.Cancelled
        });

        var uow = new FakeUnitOfWork();
        var handler = new CancelPaymentHandler(
            purchaseRepo,
            uow,
            new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true },
            new CancelPaymentValidator());

        var result = await handler.HandleAsync(new CancelPaymentCommand(55503));

        Assert.True(result.IsSuccess);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task CancelPayment_WhenOwnedByAnotherRecruiter_ThrowsInsufficientPermissions()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 55504,
            RecruiterId = "recruiter-owner",
            Status = PaymentStatus.Pending
        });

        var handler = new CancelPaymentHandler(
            purchaseRepo,
            new FakeUnitOfWork(),
            new FakeCurrentUser { UserId = "recruiter-other", Role = "RECRUITER", IsAuthenticated = true },
            new CancelPaymentValidator());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new CancelPaymentCommand(55504)));

        Assert.Equal(ErrorCode.PaymentOwnershipRequired, ex.ErrorCode);
    }

    [Fact]
    public void CancelPaymentValidator_WhenOrderCodeInvalid_ThrowsValidationException()
    {
        var validator = new CancelPaymentValidator();
        Assert.Throws<ValidationException>(() => validator.Validate(new CancelPaymentCommand(0)));
    }

    [Fact]
    public async Task GetPaymentStatus_WhenAlreadyPaid_ReturnsPaidWithoutCallingGateway()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 10,
            OrderCode = 77701,
            RecruiterId = "recruiter-1",
            PackageId = 3,
            PricePaid = 200000m,
            Status = PaymentStatus.Paid,
            PurchasedAtUtc = new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc),
            Package = new Package { Id = 3, Name = "Gói Chuẩn" }
        });

        var currentUser = new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new GetPaymentStatusHandler(purchaseRepo, currentUser);

        var result = await handler.HandleAsync(new GetPaymentStatusQuery(77701));

        Assert.True(result.IsSuccess);
        Assert.Equal("PAID", result.Value.Status);
        Assert.Equal("Gói Chuẩn", result.Value.PackageName);
        Assert.Equal(200000m, result.Value.PricePaid);
    }

    [Fact]
    public async Task GetPaymentStatus_WhenPendingInDbButPaidOnPayOS_SyncsToPaidAndCreditsQuota()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        var pkg = new Package { Id = 3, Name = "Gói Chuẩn", Price = 200000m, NormalPostLimit = 5, UrgentPostLimit = 2, IsActive = true };
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 11,
            OrderCode = 77702,
            RecruiterId = "recruiter-1",
            PackageId = 3,
            PricePaid = 200000m,
            Status = PaymentStatus.Pending,
            PurchasedAtUtc = new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc),
            Package = pkg
        });

        var recruiterRepo = new FakeRecruiterRepository();
        recruiterRepo.ExistingRecruiterIds.Add("recruiter-1");

        var gateway = new FakePaymentGateway
        {
            StatusResult = new ProviderPaymentStatusResult(
                Status: "PAID",
                AmountPaid: 200000m,
                ReferenceId: "REF-77702",
                RawPayload: """{"status":"PAID"}""")
        };

        var uow = new FakeUnitOfWork();
        var webhookHandler = new ProcessWebhookHandler(
            purchaseRepo,
            recruiterRepo,
            gateway,
            uow,
            new NoOpEmailSender());

        var currentUser = new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new GetPaymentStatusHandler(purchaseRepo, currentUser, gateway, webhookHandler, uow);

        var result = await handler.HandleAsync(new GetPaymentStatusQuery(77702));

        Assert.True(result.IsSuccess);
        Assert.Equal("PAID", result.Value.Status);
        Assert.Equal(5, recruiterRepo.Quotas["recruiter-1"].NormalPostsRemaining);
        Assert.Equal(2, recruiterRepo.Quotas["recruiter-1"].UrgentPostsRemaining);
    }

    [Fact]
    public async Task GetPaymentStatus_WhenPendingInDbButCancelledOnPayOS_SyncsToCancelled()
    {
        var purchaseRepo = new FakePackagePurchaseRepository();
        purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 12,
            OrderCode = 77703,
            RecruiterId = "recruiter-1",
            PackageId = 3,
            PricePaid = 200000m,
            Status = PaymentStatus.Pending,
            Package = new Package { Id = 3, Name = "Gói Chuẩn" }
        });

        var gateway = new FakePaymentGateway
        {
            StatusResult = new ProviderPaymentStatusResult("CANCELLED", 0m, null, "{}")
        };
        var uow = new FakeUnitOfWork();
        var currentUser = new FakeCurrentUser { UserId = "recruiter-1", Role = "RECRUITER", IsAuthenticated = true };
        var handler = new GetPaymentStatusHandler(purchaseRepo, currentUser, gateway, null, uow);

        var result = await handler.HandleAsync(new GetPaymentStatusQuery(77703));

        Assert.True(result.IsSuccess);
        Assert.Equal("CANCELLED", result.Value.Status);
        Assert.Equal(1, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task GetRecruiterQuota_WhenQuotaExistsOrMissing_ReturnsExpectedBalances()
    {
        var repo = new FakeRecruiterRepository();
        repo.ExistingRecruiterIds.Add("rec-with-quota");
        repo.ExistingRecruiterIds.Add("rec-no-quota");
        repo.Quotas["rec-with-quota"] = new RecruiterQuota
        {
            RecruiterId = "rec-with-quota",
            NormalPostsRemaining = 12,
            UrgentPostsRemaining = 4
        };

        var userWithQuota = new FakeCurrentUser { UserId = "rec-with-quota", IsAuthenticated = true };
        var handler1 = new GetRecruiterQuotaHandler(repo, userWithQuota);
        var res1 = await handler1.HandleAsync(new GetRecruiterQuotaQuery());
        Assert.True(res1.IsSuccess);
        Assert.Equal(12, res1.Value.NormalPostsRemaining);
        Assert.Equal(4, res1.Value.UrgentPostsRemaining);

        var userNoQuota = new FakeCurrentUser { UserId = "rec-no-quota", IsAuthenticated = true };
        var handler2 = new GetRecruiterQuotaHandler(repo, userNoQuota);
        var res2 = await handler2.HandleAsync(new GetRecruiterQuotaQuery());
        Assert.True(res2.IsSuccess);
        Assert.Equal(0, res2.Value.NormalPostsRemaining);
        Assert.Equal(0, res2.Value.UrgentPostsRemaining);
    }

    [Fact]
    public async Task GetRecruiterQuotaHistory_WhenValidRecruiter_ReturnsPaginatedLedgerItems()
    {
        var repo = new FakeRecruiterRepository();
        repo.ExistingRecruiterIds.Add("recruiter-1");
        repo.Ledgers.AddRange(new[]
        {
            new RecruiterQuotaLedger
            {
                Id = 1,
                RecruiterId = "recruiter-1",
                PurchaseId = 10,
                QuotaType = RecruiterQuotaLedgerQuotaType.Normal,
                QuantityChange = 5,
                Reason = RecruiterQuotaLedgerReason.PackagePurchase,
                CreatedAtUtc = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc)
            },
            new RecruiterQuotaLedger
            {
                Id = 2,
                RecruiterId = "recruiter-1",
                JobId = 99,
                QuotaType = RecruiterQuotaLedgerQuotaType.Urgent,
                QuantityChange = -1,
                Reason = RecruiterQuotaLedgerReason.JobPosted,
                CreatedAtUtc = new DateTime(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc)
            }
        });

        var user = new FakeCurrentUser { UserId = "recruiter-1", IsAuthenticated = true };
        var handler = new GetRecruiterQuotaHistoryHandler(repo, user);

        var result = await handler.HandleAsync(new GetRecruiterQuotaHistoryQuery(PageNumber: 1, PageSize: 10));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalCount);
        Assert.Equal("URGENT", result.Value.Items.First().QuotaType);
        Assert.Equal(-1, result.Value.Items.First().QuantityChange);
        Assert.Equal("JOBPOSTED", result.Value.Items.First().Reason);
    }

    [Fact]
    public async Task GetRecruiterQuotaHistory_WhenRecruiterNotFound_ThrowsRecruiterNotFound()
    {
        var repo = new FakeRecruiterRepository();
        var user = new FakeCurrentUser { UserId = "missing-rec", IsAuthenticated = true };
        var handler = new GetRecruiterQuotaHistoryHandler(repo, user);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetRecruiterQuotaHistoryQuery()));

        Assert.Equal(ErrorCode.RecruiterNotFound, ex.ErrorCode);
    }
}
