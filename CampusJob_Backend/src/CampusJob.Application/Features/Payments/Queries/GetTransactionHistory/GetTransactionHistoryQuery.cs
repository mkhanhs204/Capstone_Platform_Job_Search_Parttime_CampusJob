using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;

public record GetTransactionHistoryQuery(
    string RecruiterId,
    PaymentStatus? Status = null,
    DateTime? FromDateUtc = null,
    DateTime? ToDateUtc = null
);
