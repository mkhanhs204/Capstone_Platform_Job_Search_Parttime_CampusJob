using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using Xunit;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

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

    private class FakeEmailSender : IEmailSender
    {
        public readonly List<PaymentBillEmailModel> SentBills = new();
        public bool ShouldThrow { get; set; }

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SendPaymentBillEmailAsync(PaymentBillEmailModel bill, CancellationToken cancellationToken = default)
        {
            if (ShouldThrow)
            {
                throw new AppException(ErrorCode.EmailSendingFailed);
            }

            SentBills.Add(bill);
            return Task.CompletedTask;
        }
    }

    private readonly FakePackagePurchaseRepository _purchaseRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakePaymentGateway _paymentGateway = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeEmailSender _emailSender = new();

    private ProcessWebhookHandler CreateHandler(ISystemAudit? audit = null)
    {
        return new ProcessWebhookHandler(_purchaseRepo, _recruiterRepo, _paymentGateway, _unitOfWork, _emailSender, audit: audit);
    }

    private sealed class RecordingAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = new();
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default) { Logs.Add(log); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Audit_DuplicateWebhookRecordsOutcomeWithoutCreditingAgainOrUsingCallerIdentity()
    {
        var audit = new RecordingAudit();
        _purchaseRepo.Purchases.Add(new RecruiterPackagePurchase { Id = 10, OrderCode = 10010, RecruiterId = "rec-1", Status = PaymentStatus.Paid });
        using var scope = AuditLog.Begin(new("unrelated-caller", Source: "API"));
        await CreateHandler(audit).HandleAsync(new ProcessWebhookCommand(10010, true, ProviderEventId: "event-1"));
        Assert.Equal(new[] { "PAYMENT_WEBHOOK_RECEIVED", "PAYMENT_WEBHOOK_DUPLICATE" }, audit.Logs.Select(log => log.EventType));
        Assert.All(audit.Logs, log => Assert.Null(log.ActorUserId));
        Assert.Empty(_recruiterRepo.Ledgers); Assert.Equal(0, _unitOfWork.CommitCallCount);
    }

    [Fact]
    public async Task Audit_InvalidSignatureDoesNotStoreTheSignatureOrWebhookBody()
    {
        var audit = new RecordingAudit();
        await Assert.ThrowsAsync<AppException>(() => CreateHandler(audit).HandleAsync(new ProcessWebhookCommand(10, true, Payload: "private-webhook-body", Signature: "invalid_sig")));
        Assert.Equal("PAYMENT_WEBHOOK_REJECTED", audit.Logs.Last().EventType);
        Assert.All(audit.Logs, log => Assert.DoesNotContain("private-webhook-body", log.DetailsJson));
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task Audit_PaidWebhookProducesOneCommittedSuccessAcrossRepeatedDelivery()
    {
        var audit = new RecordingAudit();
        _purchaseRepo.Purchases.Add(new RecruiterPackagePurchase
        {
            Id = 11, OrderCode = 10011, RecruiterId = "rec-1", Status = PaymentStatus.Pending, PricePaid = 100,
            Package = new Package { Id = 1, NormalPostLimit = 5, UrgentPostLimit = 2 }
        });
        var handler = CreateHandler(audit); var command = new ProcessWebhookCommand(10011, true, ProviderEventId: "event-2", AmountPaid: 100);
        await handler.HandleAsync(command); await handler.HandleAsync(command);
        Assert.Single(audit.Logs.Where(log => log.EventType == "PAYMENT_WEBHOOK_PROCESSED"));
        Assert.Single(audit.Logs.Where(log => log.EventType == "PAYMENT_WEBHOOK_DUPLICATE"));
        Assert.Equal(2, _recruiterRepo.Ledgers.Count); Assert.Equal(1, _unitOfWork.CommitCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenSignatureIsInvalid()
    {
        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(12345, true, null, "{\"code\":\"00\"}", "invalid_sig");

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidPaymentWebhookSignature.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPurchaseNotFound()
    {
        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(99999, true);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.PaymentOrderNotFound.Code, ex.ErrorCode.Code);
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
        Assert.Empty(_emailSender.SentBills);
    }

    [Fact]
    public async Task HandleAsync_ShouldCreditQuotaAndCreateLedgerAndSendBillEmail_WhenPaymentVerified()
    {
        // Arrange (BR-03 & BR-05)
        var package = new Package
        {
            Id = 10,
            Name = "Vip Pro",
            NormalPostLimit = 15,
            UrgentPostLimit = 3
        };

        var recruiter = new Recruiter
        {
            Id = "rec-1",
            CompanyName = "FPT Software",
            User = new User
            {
                Id = "rec-1",
                Email = "hr@fpt.com",
                FullName = "Nguyễn Văn A"
            }
        };

        var purchase = new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 66666,
            RecruiterId = "rec-1",
            PricePaid = 500000,
            Status = PaymentStatus.Pending,
            Package = package,
            Recruiter = recruiter
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(66666, true, ProviderEventId: "TF123456", AmountPaid: 500000);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        Assert.Equal(PaymentStatus.Paid, purchase.Status);

        Assert.True(_recruiterRepo.Quotas.ContainsKey("rec-1"));
        var quota = _recruiterRepo.Quotas["rec-1"];
        Assert.Equal(15, quota.NormalPostsRemaining);
        Assert.Equal(3, quota.UrgentPostsRemaining);

        Assert.Equal(2, _recruiterRepo.Ledgers.Count);
        Assert.Contains(_recruiterRepo.Ledgers, l => l.QuotaType == RecruiterQuotaLedgerQuotaType.Normal && l.QuantityChange == 15);
        Assert.Contains(_recruiterRepo.Ledgers, l => l.QuotaType == RecruiterQuotaLedgerQuotaType.Urgent && l.QuantityChange == 3);
        Assert.Equal(1, _unitOfWork.CommitCallCount);

        // Verify Bill Email Sent
        Assert.Single(_emailSender.SentBills);
        var sentBill = _emailSender.SentBills[0];
        Assert.Equal("hr@fpt.com", sentBill.ToEmail);
        Assert.Equal("Nguyễn Văn A", sentBill.RecipientName);
        Assert.Equal("FPT Software", sentBill.CompanyName);
        Assert.Equal(66666, sentBill.OrderCode);
        Assert.Equal("Vip Pro", sentBill.PackageName);
        Assert.Equal(500000, sentBill.AmountPaid);
        Assert.Equal(15, sentBill.NormalPostsAdded);
        Assert.Equal(3, sentBill.UrgentPostsAdded);
        Assert.Equal(15, sentBill.TotalNormalPostsRemaining);
        Assert.Equal(3, sentBill.TotalUrgentPostsRemaining);
        Assert.Equal("TF123456", sentBill.TransactionReference);
    }

    [Fact]
    public async Task HandleAsync_ShouldStillSucceedAndNotRollback_WhenBillEmailSendingFails()
    {
        var package = new Package
        {
            Id = 10,
            Name = "Standard",
            NormalPostLimit = 5,
            UrgentPostLimit = 1
        };

        var purchase = new RecruiterPackagePurchase
        {
            Id = 4,
            OrderCode = 66667,
            RecruiterId = "rec-1",
            PricePaid = 200000,
            Status = PaymentStatus.Pending,
            Package = package,
            Recruiter = new Recruiter
            {
                Id = "rec-1",
                CompanyName = "Test Corp",
                User = new User { Id = "rec-1", Email = "test@corp.vn", FullName = "Test User" }
            }
        };
        _purchaseRepo.Purchases.Add(purchase);
        _emailSender.ShouldThrow = true;

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(66667, true, AmountPaid: 200000);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(PaymentStatus.Paid, purchase.Status);
        Assert.Equal(1, _unitOfWork.CommitCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldMarkFailed_WhenPaymentFailed()
    {
        var purchase = new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 77777,
            RecruiterId = "rec-1",
            Status = PaymentStatus.Pending
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(77777, false);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        Assert.Equal(PaymentStatus.Failed, purchase.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
        Assert.Equal(0, _unitOfWork.CommitCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnFailureAndNotCreditQuota_WhenOrderAlreadyCancelled()
    {
        // Case 9: Payment received after order was already cancelled
        var purchase = new RecruiterPackagePurchase
        {
            Id = 2,
            OrderCode = 88888,
            RecruiterId = "rec-1",
            PricePaid = 300000,
            Status = PaymentStatus.Cancelled
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(88888, true, ProviderEventId: "TF999", Payload: "{\"code\":\"00\"}");

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentStatus.Cancelled, purchase.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
        Assert.Single(_recruiterRepo.Events);
        Assert.False(_recruiterRepo.Events[0].Processed);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnFailureAndNotCreditQuota_WhenAmountPaidIsLessThanPricePaid()
    {
        // Case 6: Customer transferred less than package price
        var purchase = new RecruiterPackagePurchase
        {
            Id = 3,
            OrderCode = 99991,
            RecruiterId = "rec-1",
            PricePaid = 500000,
            Status = PaymentStatus.Pending
        };
        _purchaseRepo.Purchases.Add(purchase);

        var handler = CreateHandler();
        var command = new ProcessWebhookCommand(99991, true, ProviderEventId: "TF998", Payload: "{\"code\":\"00\"}", AmountPaid: 499000);

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentStatus.Pending, purchase.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
        Assert.Single(_recruiterRepo.Events);
        Assert.False(_recruiterRepo.Events[0].Processed);
    }
}
