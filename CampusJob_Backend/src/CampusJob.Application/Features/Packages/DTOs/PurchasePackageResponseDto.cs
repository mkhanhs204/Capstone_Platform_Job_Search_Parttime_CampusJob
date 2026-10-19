namespace CampusJob.Application.Features.Packages.DTOs;

public record PurchasePackageResponseDto(
    long PurchaseId,
    string RecruiterId,
    long PackageId,
    string PackageName,
    long OrderCode,
    decimal PricePaid,
    string Status,
    string CheckoutUrl,
    string QrCode,
    DateTime PurchasedAtUtc,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    int? DurationDays
);
