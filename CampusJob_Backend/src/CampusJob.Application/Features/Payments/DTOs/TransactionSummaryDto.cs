namespace CampusJob.Application.Features.Payments.DTOs;

public record TransactionSummaryDto(
    decimal TotalRevenue,
    int PaidCount,
    int PendingCount,
    int CancelledCount,
    int TotalCount
);
