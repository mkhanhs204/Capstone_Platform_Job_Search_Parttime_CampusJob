using CampusJob.Application.Common.Models;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IRecruiterRepository
{
    Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Recruiter?> GetByIdWithUserAsync(string id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> IsCitizenIdHashUsedByAnotherRecruiterAsync(string citizenIdHash, string currentRecruiterId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    Task AddAsync(Recruiter recruiter, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task UpdateAsync(Recruiter recruiter, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default);
    Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default);
    Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(Array.Empty<RecruiterQuotaLedger>());
    Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(
        string recruiterId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new PaginatedResult<RecruiterQuotaLedger>(Array.Empty<RecruiterQuotaLedger>(), 0, pageNumber, pageSize));
    Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default);
    Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default);
}
