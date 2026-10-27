namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

public record PurchasePackageCommand(
    long PackageId = 0,
    string? ReturnUrl = null,
    string? CancelUrl = null
);
