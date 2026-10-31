using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;

public class UpdateJobCriteriaValidator
{
    public void Validate(UpdateJobCriteriaCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.JobId <= 0)
            errors["JobId"] = ["A valid JobId greater than 0 is required."];

        JobCriteriaValidationRules.ValidateCriteria(command.Criteria, errors, "Criteria");

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
