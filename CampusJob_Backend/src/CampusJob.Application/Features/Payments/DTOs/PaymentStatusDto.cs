namespace CampusJob.Application.Features.Payments.DTOs;

public record PaymentStatusDto(
    long PurchaseId,
    long OrderCode,
    string Status,
    decimal PricePaid,
    DateTime PurchasedAtUtc,
    long PackageId,
    string PackageName
);
