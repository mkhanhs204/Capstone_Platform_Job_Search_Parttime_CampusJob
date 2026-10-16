using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IPackagePurchaseRepository
{
    Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        CampusJob.Domain.Enums.PaymentStatus? status = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        CancellationToken cancellationToken = default);
    Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default);
    Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default);
    Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default);
}
