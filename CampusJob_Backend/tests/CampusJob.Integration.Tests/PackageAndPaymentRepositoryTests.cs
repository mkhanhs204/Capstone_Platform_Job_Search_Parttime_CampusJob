using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class PackageAndPaymentRepositoryTests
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

    private static DbContextOptions<CampusJobDbContext> CreateInMemoryOptions()
        => new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task PackageRepository_CrudAndQueries_PersistAndFilterCorrectly()
    {
        await using var context = new TestDbContext(CreateInMemoryOptions());
        var repo = new PackageRepository(context);

        var p1 = new Package { Id = 1, Name = "Gói Khởi Đầu", Description = "Gói 1", Price = 50000m, NormalPostLimit = 3, UrgentPostLimit = 0, IsActive = true };
        var p2 = new Package { Id = 2, Name = "Gói Doanh Nghiệp", Description = "Gói 2", Price = 200000m, NormalPostLimit = 15, UrgentPostLimit = 5, IsActive = false };

        await repo.AddAsync(p1);
        await repo.AddAsync(p2);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var active = await repo.GetActivePackagesAsync();
        Assert.Single(active);
        Assert.Equal("Gói Khởi Đầu", active[0].Name);

        var all = await repo.GetAllPackagesAsync();
        Assert.Equal(2, all.Count);

        Assert.NotNull(await repo.GetByIdAsync(1));
        Assert.Null(await repo.GetByIdAsync(2));
        Assert.NotNull(await repo.GetByIdIncludeInactiveAsync(2));

        Assert.True(await repo.ExistsByNameAsync("  gói khởi đầu  "));
        Assert.False(await repo.ExistsByNameExceptIdAsync("Gói Khởi Đầu", 1));
        Assert.True(await repo.ExistsByNameExceptIdAsync("Gói Khởi Đầu", 2));
        Assert.False(await repo.HasPurchasesAsync(1));

        var toUpdate = await repo.GetForUpdateAsync(2);
        Assert.NotNull(toUpdate);
        toUpdate!.IsActive = true;
        await repo.UpdateAsync(toUpdate);
        await context.SaveChangesAsync();

        Assert.Equal(2, (await repo.GetActivePackagesAsync()).Count);

        await repo.DeleteAsync(toUpdate);
        await context.SaveChangesAsync();
        Assert.Single(await repo.GetAllPackagesAsync());
    }

    [Fact]
    public async Task PackagePurchaseRepository_ManagerTransactions_Summary_AndHistory_WorkCorrectly()
    {
        await using var context = new TestDbContext(CreateInMemoryOptions());
        var repo = new PackagePurchaseRepository(context);
        var now = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);

        context.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        context.Users.AddRange(
            new User { Id = "rec-1", Username = "rec1", Email = "rec1@a.vn", RoleId = 4 },
            new User { Id = "rec-2", Username = "rec2", Email = "rec2@b.vn", RoleId = 4 });
        context.Recruiters.AddRange(
            new Recruiter { Id = "rec-1", CompanyName = "Alpha Studio", CompanyAddress = "HN" },
            new Recruiter { Id = "rec-2", CompanyName = "Beta Logistics", CompanyAddress = "HCM" });
        context.Packages.AddRange(
            new Package { Id = 1, Name = "Gói Cơ Bản", Price = 100000m, NormalPostLimit = 5, UrgentPostLimit = 1, IsActive = true },
            new Package { Id = 2, Name = "Gói VIP", Price = 300000m, NormalPostLimit = 20, UrgentPostLimit = 5, IsActive = true });

        await repo.AddAsync(new RecruiterPackagePurchase
        {
            Id = 1, OrderCode = 1001, RecruiterId = "rec-1", PackageId = 1,
            PricePaid = 100000m, Status = PaymentStatus.Paid, PurchasedAtUtc = now.AddDays(-2)
        });
        await repo.AddAsync(new RecruiterPackagePurchase
        {
            Id = 2, OrderCode = 1002, RecruiterId = "rec-1", PackageId = 2,
            PricePaid = 300000m, Status = PaymentStatus.Pending, PurchasedAtUtc = now.AddMinutes(-10)
        });
        await repo.AddAsync(new RecruiterPackagePurchase
        {
            Id = 3, OrderCode = 1003, RecruiterId = "rec-2", PackageId = 2,
            PricePaid = 300000m, Status = PaymentStatus.Paid, PurchasedAtUtc = now.AddDays(-1)
        });
        await repo.AddAsync(new RecruiterPackagePurchase
        {
            Id = 4, OrderCode = 1004, RecruiterId = "rec-2", PackageId = 1,
            PricePaid = 100000m, Status = PaymentStatus.Cancelled, PurchasedAtUtc = now.AddHours(-5)
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.True(await repo.ExistsOrderCodeAsync(1001));
        Assert.False(await repo.ExistsOrderCodeAsync(9999));

        var byId = await repo.GetByIdAsync(1);
        Assert.NotNull(byId);
        Assert.Equal("Alpha Studio", byId!.Recruiter.CompanyName);
        Assert.Equal("Gói Cơ Bản", byId.Package.Name);

        var summary = await repo.GetTransactionSummaryAsync(null, null, null, null, null);
        Assert.Equal(400000m, summary.TotalRevenue);
        Assert.Equal(2, summary.PaidCount);
        Assert.Equal(1, summary.PendingCount);
        Assert.Equal(1, summary.CancelledCount);
        Assert.Equal(4, summary.TotalCount);

        var alphaFiltered = await repo.GetManagerTransactionsAsync("Alpha", null, null, null, null, 1, 10);
        Assert.Equal(2, alphaFiltered.TotalCount);

        var exportList = await repo.GetAllFilteredTransactionsAsync(null, "rec-2", PaymentStatus.Paid, null, null);
        var singleExport = Assert.Single(exportList);
        Assert.Equal(1003, singleExport.OrderCode);
        Assert.Equal("Beta Logistics", singleExport.CompanyName);

        var historyPaged = await repo.GetTransactionHistoryAsync("rec-1", PaymentStatus.Paid, null, null, 1, 10);
        Assert.Equal(1, historyPaged.TotalCount);
        Assert.Equal(1001, historyPaged.Items.Single().OrderCode);

        var expiredPending = await repo.GetExpiredPendingPurchasesAsync(now.AddMinutes(-5));
        Assert.Single(expiredPending);
        Assert.Equal(1002, expiredPending[0].OrderCode);
    }

    [Fact]
    public async Task RecruiterRepository_QuotaLedgerAndPaymentEvent_PersistAndPaginateCorrectly()
    {
        await using var context = new TestDbContext(CreateInMemoryOptions());
        var repo = new RecruiterRepository(context);
        var now = DateTime.UtcNow;

        context.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        context.Users.Add(new User { Id = "rec-1", Username = "rec1", Email = "rec1@a.vn", RoleId = 4 });
        await repo.AddAsync(new Recruiter { Id = "rec-1", CompanyName = "Alpha", CompanyAddress = "HN", CitizenIdHash = "hash-1" });
        await repo.AddQuotaAsync(new RecruiterQuota { RecruiterId = "rec-1", NormalPostsRemaining = 5, UrgentPostsRemaining = 2 });
        await repo.AddQuotaLedgerAsync(new RecruiterQuotaLedger
        {
            Id = 1, RecruiterId = "rec-1", Reason = RecruiterQuotaLedgerReason.PackagePurchase,
            QuotaType = RecruiterQuotaLedgerQuotaType.Normal, QuantityChange = 5, PurchaseId = 100, CreatedAtUtc = now.AddMinutes(-5)
        });
        await repo.AddQuotaLedgerAsync(new RecruiterQuotaLedger
        {
            Id = 2, RecruiterId = "rec-1", Reason = RecruiterQuotaLedgerReason.JobPosted,
            QuotaType = RecruiterQuotaLedgerQuotaType.Normal, QuantityChange = -1, JobId = 200, CreatedAtUtc = now
        });
        await repo.AddPaymentEventAsync(new PaymentEvent
        {
            Id = 1, PurchaseId = 100, ProviderEventId = "EVT-01",
            Payload = "{}", Processed = true, CreatedAtUtc = now
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.True(await repo.ExistsAsync("rec-1"));
        Assert.False(await repo.IsCitizenIdHashUsedByAnotherRecruiterAsync("hash-1", "rec-1"));
        Assert.True(await repo.IsCitizenIdHashUsedByAnotherRecruiterAsync("hash-1", "rec-2"));

        var quota = await repo.GetQuotaByRecruiterIdAsync("rec-1");
        Assert.NotNull(quota);
        Assert.Equal(5, quota!.NormalPostsRemaining);

        var ledgersPage = await repo.GetQuotaLedgersByRecruiterIdAsync("rec-1", pageNumber: 1, pageSize: 1);
        Assert.Equal(2, ledgersPage.TotalCount);
        Assert.Single(ledgersPage.Items);
        Assert.Equal(2, ledgersPage.Items.Single().Id);

        var evt = await repo.GetPaymentEventByProviderIdAsync("EVT-01");
        Assert.NotNull(evt);
        Assert.Equal(100, evt!.PurchaseId);
    }
}
