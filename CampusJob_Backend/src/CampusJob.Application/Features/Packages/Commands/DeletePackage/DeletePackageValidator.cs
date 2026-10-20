using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.DeletePackage;

public class DeletePackageValidator
{
    public void Validate(DeletePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.Id <= 0)
        {
            errors[nameof(command.Id)] = new[] { "ID gói dịch vụ không hợp lệ." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
