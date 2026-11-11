using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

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
            command.SalaryType,
            command.IsRemote);

        JobPostingValidationRules.ValidateSalaryTypeForJobType(command.JobType, command.SalaryType, errors);

        switch (command.JobType)
        {
            case JobType.SpecificShift:
                JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: false, errors);
                JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
                break;
            case JobType.RecurringParttime:
                JobPostingValidationRules.ValidateRecurringShifts(command.RecurringShifts, errors);
                JobPostingValidationRules.ValidateApplicationDeadline(command.ExpiredAtUtc, errors);
                break;
            case JobType.ProjectDeadline:
                JobPostingValidationRules.ValidateProjectDeadline(command.Deadline, command.Vacancies, command.ExpiredAtUtc, errors);
                JobPostingValidationRules.ValidateApplicationDeadline(command.ExpiredAtUtc, errors);
                break;
        }

        JobPostingValidationRules.ValidateSkills(command.RequiredSkills, errors);
        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
