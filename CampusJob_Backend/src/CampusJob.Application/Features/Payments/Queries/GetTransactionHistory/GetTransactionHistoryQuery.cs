using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;

public record GetTransactionHistoryQuery(
    PaymentStatus? Status = null,
    DateTime? FromDateUtc = null,
    DateTime? ToDateUtc = null,
    int PageNumber = 1,
    int PageSize = 10
);
