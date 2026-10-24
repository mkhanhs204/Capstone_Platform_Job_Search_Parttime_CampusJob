using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

public class PurchasePackageValidator
{
    public void Validate(PurchasePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.RecruiterId) || command.RecruiterId.Length > 50)
            errors[nameof(command.RecruiterId)] = new[] { "RecruiterId is required and cannot exceed 50 characters." };

        if (command.PackageId <= 0)
            errors[nameof(command.PackageId)] = new[] { "PackageId must be a positive number." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
