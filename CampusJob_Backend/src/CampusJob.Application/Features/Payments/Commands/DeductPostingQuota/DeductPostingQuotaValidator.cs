using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;

public class DeductPostingQuotaValidator
{
    public void Validate(DeductPostingQuotaCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.JobId <= 0)
        {
            errors[nameof(command.JobId)] = new[] { "JobId must be a positive number." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
