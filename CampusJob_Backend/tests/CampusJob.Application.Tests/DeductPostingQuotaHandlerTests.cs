using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class DeductPostingQuotaHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "rec_1";
        public string? Email { get; set; } = "recruiter@campusjob.vn";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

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

        public Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            var list = Ledgers.Where(l => l.RecruiterId == recruiterId).OrderByDescending(l => l.CreatedAtUtc).ToList();
            return Task.FromResult(new PaginatedResult<RecruiterQuotaLedger>(list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(), list.Count, pageNumber, pageSize));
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

    private readonly FakeCurrentUser _currentUser = new();
    private readonly DeductPostingQuotaValidator _validator = new();

    [Fact]
    public async Task HandleAsync_WhenRecruiterNotFound_ThrowsAppException()
    {
        var recruiterRepo = new FakeRecruiterRepository();
        var uow = new FakeUnitOfWork();
        _currentUser.UserId = "non_existent_recruiter";
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow, _currentUser, _validator);

        var command = new DeductPostingQuotaCommand(101, false);
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));

        Assert.Equal(ErrorCode.RecruiterNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenNormalQuotaInsufficient_ThrowsAppException()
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
        _currentUser.UserId = "rec_1";
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow, _currentUser, _validator);

        var command = new DeductPostingQuotaCommand(101, IsUrgent: false);
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));

        Assert.Equal(ErrorCode.InsufficientPostingQuota.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCalls);
    }

    [Fact]
    public async Task HandleAsync_WhenUrgentQuotaInsufficient_ThrowsAppException()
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
        _currentUser.UserId = "rec_1";
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow, _currentUser, _validator);

        var command = new DeductPostingQuotaCommand(101, IsUrgent: true);
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));

        Assert.Equal(ErrorCode.InsufficientPostingQuota.Code, ex.ErrorCode.Code);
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
        _currentUser.UserId = "rec_1";
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow, _currentUser, _validator);

        var command = new DeductPostingQuotaCommand(202, IsUrgent: false);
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
        _currentUser.UserId = "rec_1";
        var handler = new DeductPostingQuotaHandler(recruiterRepo, uow, _currentUser, _validator);

        var command = new DeductPostingQuotaCommand(303, IsUrgent: true);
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
