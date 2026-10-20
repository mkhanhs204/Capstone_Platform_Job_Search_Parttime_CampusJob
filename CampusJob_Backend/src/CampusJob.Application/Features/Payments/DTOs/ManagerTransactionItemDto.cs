namespace CampusJob.Application.Features.Payments.DTOs;

public record ManagerTransactionItemDto(
    long PurchaseId,
    long OrderCode,
    string RecruiterId,
    string CompanyName,
    long PackageId,
    string PackageName,
    decimal PricePaid,
    string Status,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int? DurationDays,
    DateTime PurchasedAtUtc
);
