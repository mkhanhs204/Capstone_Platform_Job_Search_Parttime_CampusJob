using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public class UpdateJobPostingValidator
{
    public void Validate(UpdateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        CollectCommonErrors(command, errors);
        CollectJobTypeErrors(command, command.JobType ?? JobType.SpecificShift, errors);
        ThrowIfInvalid(errors);
    }

    public void ValidateCommonFields(UpdateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        CollectCommonErrors(command, errors);
        ThrowIfInvalid(errors);
    }

    public void ValidateForStoredJobType(
        UpdateJobPostingCommand command,
        JobType storedJobType,
        bool allowJobTypeChange = false)
    {
        var errors = new Dictionary<string, string[]>();
        if (!allowJobTypeChange && command.JobType.HasValue && command.JobType.Value != storedJobType)
            errors["JobType"] = ["The job type cannot be changed when editing a job posting."];

        var effectiveJobType = allowJobTypeChange && command.JobType.HasValue
            ? command.JobType.Value
            : storedJobType;

        CollectJobTypeErrors(command, effectiveJobType, errors);
        ThrowIfInvalid(errors);
    }

    private static void CollectCommonErrors(UpdateJobPostingCommand command, Dictionary<string, string[]> errors)
    {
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

        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);
    }

    private static void CollectJobTypeErrors(UpdateJobPostingCommand command, JobType jobType, Dictionary<string, string[]> errors)
    {
        JobPostingValidationRules.ValidateSalaryTypeForJobType(jobType, command.SalaryType, errors);

        switch (jobType)
        {
            case JobType.SpecificShift:
                JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: false, errors);
                JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
                break;
            case JobType.RecurringParttime:
                JobPostingValidationRules.ValidateRecurringShifts(command.RecurringShifts, errors, isCreate: false);
                JobPostingValidationRules.ValidateRecurringDeadline(command.ExpiredAtUtc, command.RecurringShifts, errors);
                break;
            case JobType.ProjectDeadline:
                JobPostingValidationRules.ValidateProjectDeadline(command.Deadline, command.Vacancies, command.ExpiredAtUtc, errors);
                JobPostingValidationRules.ValidateApplicationDeadline(command.ExpiredAtUtc, errors);
                break;
        }
    }

    private static void ThrowIfInvalid(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
