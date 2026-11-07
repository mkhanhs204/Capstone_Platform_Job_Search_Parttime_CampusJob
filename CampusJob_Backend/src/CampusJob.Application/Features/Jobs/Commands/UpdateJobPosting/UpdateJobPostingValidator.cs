using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public class UpdateJobPostingValidator
{
    public void Validate(UpdateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.JobId <= 0)
            errors["JobId"] = ["A valid JobId is required."];

        if (command.CategoryId <= 0)
            errors["CategoryId"] = ["A valid CategoryId greater than 0 is required."];

        JobPostingValidationRules.ValidateCoreFields(
            command.Title,
            command.Description,
            command.Requirements,
            command.Address,
            command.Salary,
            command.Latitude,
            command.Longitude,
            errors,
            command.SalaryType);

        JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: false, errors);
        JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
        JobPostingValidationRules.ValidateSkills(command.RequiredSkills, errors);
        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
