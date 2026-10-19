namespace CampusJob.Application.Features.Payments.DTOs;

public record RecruiterQuotaLedgerDto(
    long Id,
    string RecruiterId,
    long? PurchaseId,
    long? JobId,
    string QuotaType,
    int QuantityChange,
    string Reason,
    DateTime CreatedAtUtc
);
