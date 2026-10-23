using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

public class PurchasePackageValidator
{
    public void Validate(PurchasePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.PackageId <= 0)
        {
            errors[nameof(command.PackageId)] = new[] { "PackageId must be a positive number." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
