using System;
using System.Collections.Generic;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs;

public static class JobCriteriaValidationRules
{
    public const int MaxCriteriaPerJob = JobCriteriaRules.MaxCriteriaPerJob;
    public const int MinCriterionNameLength = 2;
    public const int MaxCriterionNameLength = 150;
    public const int MinCriterionValueLength = 2;
    public const int MaxCriterionValueLength = 500;

    public static void ValidateCriteria<T>(
        IReadOnlyList<T>? criteria,
        Dictionary<string, string[]> errors,
        string errorKey = "CandidateCriteria") where T : IJobCriterionInput
    {
        if (criteria is null || criteria.Count == 0)
            return;

        if (criteria.Count > MaxCriteriaPerJob)
        {
            errors[errorKey] = [$"A job posting cannot have more than {MaxCriteriaPerJob} custom screening criteria."];
            return;
        }

        var itemErrors = new List<string>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < criteria.Count; i++)
        {
            var item = criteria[i];
            if (item is null)
            {
                itemErrors.Add($"Criterion #{i + 1}: Criterion item cannot be null.");
                continue;
            }
            var name = item.CriterionName?.Trim() ?? string.Empty;
            var value = item.CriterionValue?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(name))
            {
                itemErrors.Add($"Criterion #{i + 1}: CriterionName is required.");
            }
            else
            {
                if (name.Length < MinCriterionNameLength)
                    itemErrors.Add($"Criterion #{i + 1}: CriterionName must be at least {MinCriterionNameLength} characters.");
                else if (name.Length > MaxCriterionNameLength)
                    itemErrors.Add($"Criterion #{i + 1}: CriterionName cannot exceed {MaxCriterionNameLength} characters.");

                if (!seenNames.Add(name))
                    itemErrors.Add($"Criterion #{i + 1}: Duplicate CriterionName '{name}' is not allowed.");
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                itemErrors.Add($"Criterion #{i + 1}: CriterionValue is required.");
            }
            else
            {
                if (value.Length < MinCriterionValueLength)
                    itemErrors.Add($"Criterion #{i + 1}: CriterionValue must be at least {MinCriterionValueLength} characters.");
                else if (value.Length > MaxCriterionValueLength)
                    itemErrors.Add($"Criterion #{i + 1}: CriterionValue cannot exceed {MaxCriterionValueLength} characters.");
            }
        }

        if (itemErrors.Count > 0)
        {
            errors[errorKey] = itemErrors.ToArray();
        }
    }
}
