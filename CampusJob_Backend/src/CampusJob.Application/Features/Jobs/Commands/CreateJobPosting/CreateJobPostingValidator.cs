using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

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
            command.SalaryType,
            command.IsRemote);

        JobPostingValidationRules.ValidateSalaryTypeForJobType(command.JobType, command.SalaryType, errors);

        switch (command.JobType)
        {
            case JobType.SpecificShift:
                JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: true, errors);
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
