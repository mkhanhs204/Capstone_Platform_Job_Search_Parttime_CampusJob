using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;

public record GetManagerTransactionsQuery(
    string? Search = null,
    string? RecruiterId = null,
    PaymentStatus? Status = null,
    DateTime? FromDateUtc = null,
    DateTime? ToDateUtc = null,
    int PageNumber = 1,
    int PageSize = 10
);
