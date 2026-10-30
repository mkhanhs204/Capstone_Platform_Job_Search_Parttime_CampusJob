using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IPackagePurchaseRepository
{
    Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(
        string recruiterId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        CancellationToken cancellationToken = default);

    Task<PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default);
    Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default);
    Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecruiterPackagePurchase>> GetPendingPurchasesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Array.Empty<RecruiterPackagePurchase>());

    Task<IReadOnlyList<RecruiterPackagePurchase>> GetExpiredPendingPurchasesAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Array.Empty<RecruiterPackagePurchase>());

    // Dành cho Manager giám sát toàn bộ giao dịch (UC-66)
    Task<PaginatedResult<ManagerTransactionItemDto>> GetManagerTransactionsAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<TransactionSummaryDto> GetTransactionSummaryAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        CancellationToken cancellationToken = default);
}
