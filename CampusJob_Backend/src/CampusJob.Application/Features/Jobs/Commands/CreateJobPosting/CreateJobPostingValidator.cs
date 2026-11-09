using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingValidator
{
    public void Validate(CreateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.CategoryId <= 0)
            errors["CategoryId"] = ["A valid CategoryID greater than 0 is required."];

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

        JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: true, errors);
        JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
        JobPostingValidationRules.ValidateSkills(command.RequiredSkills, errors);
        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
