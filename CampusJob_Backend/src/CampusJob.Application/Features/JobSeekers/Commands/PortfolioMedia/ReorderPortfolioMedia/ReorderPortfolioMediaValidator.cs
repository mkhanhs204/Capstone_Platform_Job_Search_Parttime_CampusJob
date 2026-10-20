using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public class ReorderPortfolioMediaValidator
{
    public void Validate(ReorderPortfolioMediaCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.OrderedMediaIds == null)
        {
            errors[nameof(command.OrderedMediaIds)] = ["Ordered media IDs are required."];
        }
        else if (command.OrderedMediaIds.Any(id => id <= 0))
        {
            errors[nameof(command.OrderedMediaIds)] = ["Every media ID must be greater than zero."];
        }
        else if (command.OrderedMediaIds.Count != command.OrderedMediaIds.Distinct().Count())
        {
            errors[nameof(command.OrderedMediaIds)] = ["Ordered media IDs cannot contain duplicates."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
