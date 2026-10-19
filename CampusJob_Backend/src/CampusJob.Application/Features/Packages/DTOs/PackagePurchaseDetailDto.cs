namespace CampusJob.Application.Features.Packages.DTOs;

public record PackagePurchaseDetailDto(
    long Id,
    string RecruiterId,
    long PackageId,
    string PackageName,
    long OrderCode,
    string Status,
    decimal PricePaid,
    DateTime PurchasedAtUtc,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int? DurationDays
);
