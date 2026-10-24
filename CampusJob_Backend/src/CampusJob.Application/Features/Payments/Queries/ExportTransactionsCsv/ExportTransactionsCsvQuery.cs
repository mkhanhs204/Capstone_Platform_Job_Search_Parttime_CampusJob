using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;

public record ExportTransactionsCsvQuery(
    string? Search = null,
    string? RecruiterId = null,
    PaymentStatus? Status = null,
    DateTime? FromDateUtc = null,
    DateTime? ToDateUtc = null
);
