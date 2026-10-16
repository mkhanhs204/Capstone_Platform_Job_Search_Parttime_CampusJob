namespace CampusJob.Application.Features.Payments.DTOs;

public record TransactionHistoryItemDto(
    long PurchaseId,
    long OrderCode,
    string RecruiterId,
    long PackageId,
    string PackageName,
    decimal PricePaid,
    string Status,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int? DurationDays,
    DateTime PurchasedAtUtc
);
