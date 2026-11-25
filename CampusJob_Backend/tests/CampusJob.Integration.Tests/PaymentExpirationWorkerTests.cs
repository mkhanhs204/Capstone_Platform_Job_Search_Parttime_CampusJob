using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class PaymentExpirationWorkerTests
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

    private sealed class FakePaymentGateway : IPaymentGateway
    {
        public Dictionary<long, ProviderPaymentStatusResult> StatusByOrderCode { get; } = new();
        public List<(long OrderCode, string? Reason)> CancelledOrders { get; } = new();

        public Task<PaymentLinkResult> CreatePaymentLinkAsync(
            long orderCode,
            Money amount,
            string description,
            string returnUrl,
            string cancelUrl,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new PaymentLinkResult("https://payos.vn/checkout", orderCode.ToString(), "qr"));

        public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
            => Task.FromResult(true);

        public Task<bool> CancelPaymentLinkAsync(long orderCode, string? cancellationReason = null, CancellationToken cancellationToken = default)
        {
            CancelledOrders.Add((orderCode, cancellationReason));
            return Task.FromResult(true);
        }

        public Task<ProviderPaymentStatusResult?> GetPaymentLinkStatusAsync(long orderCode, CancellationToken cancellationToken = default)
        {
            StatusByOrderCode.TryGetValue(orderCode, out var status);
            return Task.FromResult(status);
        }
    }

    private static DbContextOptions<CampusJobDbContext> CreateInMemoryOptions()
        => new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task SyncAndExpirePendingOrdersAsync_ExpiresPendingOrdersOlderThan5Minutes_AndLeavesRecentPendingUntouched()
    {
        var dbOptions = CreateInMemoryOptions();
        await using var seedDb = new TestDbContext(dbOptions);

        seedDb.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        seedDb.Users.Add(new User { Id = "rec-1", Username = "rec1", Email = "rec1@company.vn", RoleId = 4, AccountStatus = AccountStatus.Active });
        seedDb.Recruiters.Add(new Recruiter { Id = "rec-1", CompanyName = "Tech Corp", CompanyAddress = "HN" });
        seedDb.Packages.Add(new Package { Id = 1, Name = "Gói Cơ Bản", Price = 100000m, NormalPostLimit = 5, UrgentPostLimit = 1, IsActive = true });

        seedDb.RecruiterPackagePurchases.Add(new RecruiterPackagePurchase
        {
            Id = 10,
            OrderCode = 9001,
            RecruiterId = "rec-1",
            PackageId = 1,
            PricePaid = 100000m,
            Status = PaymentStatus.Pending,
            PurchasedAtUtc = DateTime.UtcNow.AddMinutes(-10)
        });

        seedDb.RecruiterPackagePurchases.Add(new RecruiterPackagePurchase
        {
            Id = 11,
            OrderCode = 9002,
            RecruiterId = "rec-1",
            PackageId = 1,
            PricePaid = 100000m,
            Status = PaymentStatus.Pending,
            PurchasedAtUtc = DateTime.UtcNow.AddMinutes(-1)
        });
        await seedDb.SaveChangesAsync();

        var gateway = new FakePaymentGateway();
        var services = new ServiceCollection();
        services.AddScoped<CampusJobDbContext>(_ => new TestDbContext(dbOptions));
        services.AddScoped<IPackagePurchaseRepository, PackagePurchaseRepository>();
        services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        services.AddScoped<IUnitOfWork>(sp => new ContextUnitOfWork(sp.GetRequiredService<CampusJobDbContext>()));
        services.AddSingleton<IPaymentGateway>(gateway);
        services.AddScoped<ProcessWebhookHandler>();
        await using var provider = services.BuildServiceProvider();

        using var worker = new PaymentExpirationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentExpirationWorker>.Instance);

        var updated = await worker.SyncAndExpirePendingOrdersAsync();

        Assert.Equal(1, updated);
        var cancelledCall = Assert.Single(gateway.CancelledOrders);
        Assert.Equal(9001, cancelledCall.OrderCode);

        await using var verifyDb = new TestDbContext(dbOptions);
        var expiredOrder = await verifyDb.RecruiterPackagePurchases.SingleAsync(p => p.OrderCode == 9001);
        var recentOrder = await verifyDb.RecruiterPackagePurchases.SingleAsync(p => p.OrderCode == 9002);
        Assert.Equal(PaymentStatus.Cancelled, expiredOrder.Status);
        Assert.Equal(PaymentStatus.Pending, recentOrder.Status);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(-10)]
    public async Task SyncAndExpirePendingOrdersAsync_SyncsPaidAndCancelledStatusFromPayOS_AndCreditsQuota(int paidOrderAgeMinutes)
    {
        var dbOptions = CreateInMemoryOptions();
        await using var seedDb = new TestDbContext(dbOptions);

        seedDb.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        seedDb.Users.Add(new User { Id = "rec-1", Username = "rec1", Email = "rec1@company.vn", RoleId = 4, AccountStatus = AccountStatus.Active });
        seedDb.Recruiters.Add(new Recruiter { Id = "rec-1", CompanyName = "Tech Corp", CompanyAddress = "HN" });
        seedDb.Packages.Add(new Package { Id = 1, Name = "Gói VIP", Price = 250000m, NormalPostLimit = 10, UrgentPostLimit = 3, IsActive = true });

        seedDb.RecruiterPackagePurchases.AddRange(
            new RecruiterPackagePurchase
            {
                Id = 20,
                OrderCode = 9101,
                RecruiterId = "rec-1",
                PackageId = 1,
                PricePaid = 250000m,
                Status = PaymentStatus.Pending,
                PurchasedAtUtc = DateTime.UtcNow.AddMinutes(paidOrderAgeMinutes)
            },
            new RecruiterPackagePurchase
            {
                Id = 21,
                OrderCode = 9102,
                RecruiterId = "rec-1",
                PackageId = 1,
                PricePaid = 250000m,
                Status = PaymentStatus.Pending,
                PurchasedAtUtc = DateTime.UtcNow.AddMinutes(-2)
            });
        await seedDb.SaveChangesAsync();

        var gateway = new FakePaymentGateway();
        gateway.StatusByOrderCode[9101] = new ProviderPaymentStatusResult("PAID", 250000m, "REF-9101", """{"status":"PAID"}""");
        gateway.StatusByOrderCode[9102] = new ProviderPaymentStatusResult("CANCELLED", 0m, null, """{"status":"CANCELLED"}""");

        var services = new ServiceCollection();
        services.AddScoped<CampusJobDbContext>(_ => new TestDbContext(dbOptions));
        services.AddScoped<IPackagePurchaseRepository, PackagePurchaseRepository>();
        services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        services.AddScoped<IUnitOfWork>(sp => new ContextUnitOfWork(sp.GetRequiredService<CampusJobDbContext>()));
        services.AddSingleton<IPaymentGateway>(gateway);
        services.AddScoped<ProcessWebhookHandler>();
        await using var provider = services.BuildServiceProvider();

        using var worker = new PaymentExpirationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentExpirationWorker>.Instance);

        var updated = await worker.SyncAndExpirePendingOrdersAsync();
        Assert.Equal(2, updated);

        await using var verifyDb = new TestDbContext(dbOptions);
        var paidOrder = await verifyDb.RecruiterPackagePurchases.SingleAsync(p => p.OrderCode == 9101);
        var cancelledOrder = await verifyDb.RecruiterPackagePurchases.SingleAsync(p => p.OrderCode == 9102);
        Assert.Equal(PaymentStatus.Paid, paidOrder.Status);
        Assert.Equal(PaymentStatus.Cancelled, cancelledOrder.Status);

        var quota = await verifyDb.RecruiterQuotas.SingleAsync(q => q.RecruiterId == "rec-1");
        Assert.Equal(10, quota.NormalPostsRemaining);
        Assert.Equal(3, quota.UrgentPostsRemaining);

        var ledgers = await verifyDb.RecruiterQuotaLedgers.Where(l => l.RecruiterId == "rec-1").ToListAsync();
        Assert.Equal(2, ledgers.Count);
    }
}
