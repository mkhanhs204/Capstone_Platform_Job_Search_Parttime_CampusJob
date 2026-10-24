using CampusJob.Application.Common.Models;

namespace CampusJob.Application.Features.Payments.DTOs;

public record ManagerTransactionsResultDto(
    TransactionSummaryDto Summary,
    PaginatedResult<ManagerTransactionItemDto> Transactions
);
