using System.Collections.Generic;
using System.Linq;
using CampusJob.Domain.Entities;

namespace CampusJob.Domain.Rules;

public static class JobCriteriaRules
{
    public const int MaxCriteriaPerJob = 5;

    public static bool HasCriteriaChanged(
        IEnumerable<JobCandidateCriterion> currentCriteria,
        IEnumerable<(long? Id, string Name, string Value, bool IsRequired)> incomingCriteria)
    {
        var currentList = currentCriteria as IReadOnlyCollection<JobCandidateCriterion> ?? currentCriteria.ToList();
        var incomingList = incomingCriteria as IReadOnlyCollection<(long? Id, string Name, string Value, bool IsRequired)> ?? incomingCriteria.ToList();

        if (currentList.Count == 0 && incomingList.Count == 0)
            return false;

        if (currentList.Count != incomingList.Count)
            return true;

        var existingById = currentList.ToDictionary(c => c.Id);

        foreach (var (id, name, value, isRequired) in incomingList)
        {
            if (!id.HasValue || !existingById.TryGetValue(id.Value, out var existing))
                return true;

            if (!string.Equals(existing.CriterionName, name.Trim(), StringComparison.Ordinal) ||
                !string.Equals(existing.CriterionValue, value.Trim(), StringComparison.Ordinal) ||
                existing.IsRequired != isRequired)
            {
                return true;
            }
        }

        return false;
    }
}
