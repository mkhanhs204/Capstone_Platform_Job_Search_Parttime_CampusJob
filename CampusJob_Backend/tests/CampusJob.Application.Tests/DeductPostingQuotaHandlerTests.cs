using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class DeductPostingQuotaHandlerTests
{
    private class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly HashSet<string> ExistingRecruiterIds = new();
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<Recruiter?>(null);
        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(ExistingRecruiterIds.Contains(id));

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

        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default) => Task.FromResult<PaymentEvent?>(null);
        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task HandleAsync_WhenRecruiterNotFound_ReturnsFailure()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        var uow = new FakeUnitOfWork();
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow);

        var command = new DeductPostingQuotaCommand("non_existent_recruiter", 101, false);
        var result = await handler.HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Contains("not found", result.Error);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenNormalQuotaInsufficient_ReturnsFailure()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        recruiterRepo.ExistingRecruiterIds.Add("rec_1");
        recruiterRepo.Quotas["rec_1"] = new RecruiterQuota
        {
            RecruiterId = "rec_1",
            NormalPostsRemaining = 0,
            UrgentPostsRemaining = 5
        };
        var uow = new FakeUnitOfWork();
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow);

        var command = new DeductPostingQuotaCommand("rec_1", 101, IsUrgent: false);
        var result = await handler.HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Contains("NORMAL", result.Error);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenUrgentQuotaInsufficient_ReturnsFailure()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        recruiterRepo.ExistingRecruiterIds.Add("rec_1");
        recruiterRepo.Quotas["rec_1"] = new RecruiterQuota
        {
            RecruiterId = "rec_1",
            NormalPostsRemaining = 5,
            UrgentPostsRemaining = 0
        };
        var uow = new FakeUnitOfWork();
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow);

        var command = new DeductPostingQuotaCommand("rec_1", 101, IsUrgent: true);
        var result = await handler.HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Contains("URGENT", result.Error);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenNormalQuotaAvailable_DeductsAndRecordsLedger()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        recruiterRepo.ExistingRecruiterIds.Add("rec_1");
        recruiterRepo.Quotas["rec_1"] = new RecruiterQuota
        {
            RecruiterId = "rec_1",
            NormalPostsRemaining = 3,
            UrgentPostsRemaining = 1
        };
        var uow = new FakeUnitOfWork();
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow);

        var command = new DeductPostingQuotaCommand("rec_1", 202, IsUrgent: false);
        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, recruiterRepo.Quotas["rec_1"].NormalPostsRemaining);
        Assert.Equal(1, recruiterRepo.Quotas["rec_1"].UrgentPostsRemaining);
        Assert.Single(recruiterRepo.Ledgers);
        var ledger = recruiterRepo.Ledgers[0];
        Assert.Equal("rec_1", ledger.RecruiterId);
        Assert.Equal(202, ledger.JobId);
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Normal, ledger.QuotaType);
        Assert.Equal(-1, ledger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.JobPosted, ledger.Reason);
        Assert.Equal(1, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenUrgentQuotaAvailable_DeductsAndRecordsLedger()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        recruiterRepo.ExistingRecruiterIds.Add("rec_1");
        recruiterRepo.Quotas["rec_1"] = new RecruiterQuota
        {
            RecruiterId = "rec_1",
            NormalPostsRemaining = 3,
            UrgentPostsRemaining = 2
        };
        var uow = new FakeUnitOfWork();
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow);

        var command = new DeductPostingQuotaCommand("rec_1", 303, IsUrgent: true);
        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, recruiterRepo.Quotas["rec_1"].NormalPostsRemaining);
        Assert.Equal(1, recruiterRepo.Quotas["rec_1"].UrgentPostsRemaining);
        Assert.Single(recruiterRepo.Ledgers);
        var ledger = recruiterRepo.Ledgers[0];
        Assert.Equal("rec_1", ledger.RecruiterId);
        Assert.Equal(303, ledger.JobId);
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Urgent, ledger.QuotaType);
        Assert.Equal(-1, ledger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.JobPosted, ledger.Reason);
        Assert.Equal(1, uow.SaveChangesCalls);
    }
}
