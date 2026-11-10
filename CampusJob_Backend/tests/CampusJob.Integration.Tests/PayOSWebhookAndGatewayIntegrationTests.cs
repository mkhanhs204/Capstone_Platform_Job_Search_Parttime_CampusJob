using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.API.Webhooks;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using CampusJob.Infrastructure.Integrations.PayOS;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class PayOSWebhookAndGatewayIntegrationTests
{
    private sealed class TestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }

    private sealed class ContextUnitOfWork(CampusJobDbContext context) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => context.SaveChangesAsync(cancellationToken);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSystemAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = new();

        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePaymentGateway : IPaymentGateway
    {
        public bool VerifyResult { get; set; } = true;

        public Task<PaymentLinkResult> CreatePaymentLinkAsync(
            long orderCode,
            Money amount,
            string description,
            string returnUrl,
            string cancelUrl,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new PaymentLinkResult("https://payos.vn/checkout", orderCode.ToString(), "qr"));

        public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
            => Task.FromResult(VerifyResult);

        public Task<bool> CancelPaymentLinkAsync(long orderCode, string? cancellationReason = null, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<ProviderPaymentStatusResult?> GetPaymentLinkStatusAsync(long orderCode, CancellationToken cancellationToken = default)
            => Task.FromResult<ProviderPaymentStatusResult?>(null);
    }

    private static DbContextOptions<CampusJobDbContext> CreateInMemoryOptions()
        => new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task PayOSWebhookController_HandlesVerificationPayload_InvalidSignature_AndValidPaymentEndToEnd()
    {
        await using var context = new TestDbContext(CreateInMemoryOptions());
        context.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        context.Users.Add(new User { Id = "rec-1", Username = "rec1", Email = "rec1@company.vn", RoleId = 4, AccountStatus = AccountStatus.Active });
        context.Recruiters.Add(new Recruiter { Id = "rec-1", CompanyName = "Tech Corp", CompanyAddress = "HN" });
        context.Packages.Add(new Package { Id = 1, Name = "Gói Chuẩn", Price = 150000m, NormalPostLimit = 5, UrgentPostLimit = 2, IsActive = true });
        context.RecruiterPackagePurchases.Add(new RecruiterPackagePurchase
        {
            Id = 50, OrderCode = 8888, RecruiterId = "rec-1", PackageId = 1,
            PricePaid = 150000m, Status = PaymentStatus.Pending, PurchasedAtUtc = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var gateway = new FakePaymentGateway();
        var audit = new FakeSystemAudit();
        var purchaseRepo = new PackagePurchaseRepository(context);
        var recruiterRepo = new RecruiterRepository(context);
        var uow = new ContextUnitOfWork(context);
        var handler = new ProcessWebhookHandler(purchaseRepo, recruiterRepo, gateway, uow, audit: audit);
        var controller = new PayOSWebhookController(gateway, handler, NullLogger<PayOSWebhookController>.Instance, audit);

        using var verifyDoc = JsonDocument.Parse("""{"code":"00","success":true,"data":{"orderCode":123,"description":"VQRIO123","amount":3000}}""");
        var verifyResp = await controller.HandleWebhook(verifyDoc.RootElement, null);
        Assert.IsType<OkObjectResult>(verifyResp);
        Assert.Contains(audit.Logs, l => l.EventType == "PAYMENT_WEBHOOK_URL_VERIFIED");

        gateway.VerifyResult = false;
        using var invalidDoc = JsonDocument.Parse("""{"code":"00","success":true,"data":{"orderCode":8888,"amount":150000,"reference":"REF-8888"}}""");
        var invalidResp = await controller.HandleWebhook(invalidDoc.RootElement, "bad-sig");
        Assert.IsType<BadRequestObjectResult>(invalidResp);
        Assert.Contains(audit.Logs, l => l.EventType == "PAYMENT_WEBHOOK_REJECTED" && l.Category == SystemLogCategory.Security);

        gateway.VerifyResult = true;
        var validResp = await controller.HandleWebhook(invalidDoc.RootElement, "valid-sig");
        Assert.IsType<OkObjectResult>(validResp);

        var updatedOrder = await context.RecruiterPackagePurchases.SingleAsync(p => p.OrderCode == 8888);
        Assert.Equal(PaymentStatus.Paid, updatedOrder.Status);
        var quota = await context.RecruiterQuotas.SingleAsync(q => q.RecruiterId == "rec-1");
        Assert.Equal(5, quota.NormalPostsRemaining);
        Assert.Equal(2, quota.UrgentPostsRemaining);
    }

    [Fact]
    public async Task PayOSPaymentGateway_VerifyWebhookDataAsync_VerifiesHmacSha256SignatureOnSortedDataFields()
    {
        const string checksumKey = "test-payos-checksum-secret-key-2026";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PayOS:ChecksumKey"] = checksumKey
            })
            .Build();

        var payosClient = new global::PayOS.PayOSClient(new global::PayOS.PayOSOptions
        {
            ClientId = "test-client",
            ApiKey = "test-api-key",
            ChecksumKey = checksumKey
        });

        var gateway = new PayOSPaymentGateway(payosClient, config);

        const string queryString = "amount=150000&description=CJ 8888&orderCode=8888&reference=FT26110";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(checksumKey));
        var validSignature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(queryString))).ToLowerInvariant();

        const string payload = """
        {
            "code": "00",
            "desc": "success",
            "success": true,
            "data": {
                "orderCode": 8888,
                "amount": 150000,
                "description": "CJ 8888",
                "reference": "FT26110"
            }
        }
        """;

        Assert.True(await gateway.VerifyWebhookDataAsync(payload, validSignature));
        Assert.False(await gateway.VerifyWebhookDataAsync(payload, "0000000000000000000000000000000000000000000000000000000000000000"));
        Assert.False(await gateway.VerifyWebhookDataAsync("", validSignature));
    }
}
