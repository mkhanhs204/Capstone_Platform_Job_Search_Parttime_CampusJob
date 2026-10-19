namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

public record PurchasePackageCommand(
    string RecruiterId,
    long PackageId,
    string? ReturnUrl = null,
    string? CancelUrl = null
);
