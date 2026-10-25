using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IRecruiterRepository
{
    Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Recruiter?> GetByIdWithUserAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> IsCitizenIdHashUsedByAnotherRecruiterAsync(string citizenIdHash, string currentRecruiterId, CancellationToken cancellationToken = default);
    Task AddAsync(Recruiter recruiter, CancellationToken cancellationToken = default);
    Task UpdateAsync(Recruiter recruiter, CancellationToken cancellationToken = default);
    Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default);
    Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default);
    Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default);
    Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default);
}
