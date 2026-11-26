using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Services;

namespace CampusJob.Application.Features.Jobs;

public static class JobSearchSalary
{
    public static bool HasSalaryFilter(JobSearchCriteriaDto criteria) =>
        criteria.SalaryType.HasValue
        || (criteria.MinSalary.HasValue && criteria.MinSalary.Value > 0)
        || (criteria.MaxSalary.HasValue && criteria.MaxSalary.Value > 0);

    public static bool Matches(Job job, JobSearchCriteriaDto criteria)
    {
        if (criteria.SalaryType.HasValue && job.SalaryType != criteria.SalaryType.Value)
            return false;

        var hasMin = criteria.MinSalary.HasValue && criteria.MinSalary.Value > 0;
        var hasMax = criteria.MaxSalary.HasValue && criteria.MaxSalary.Value > 0;
        if (!hasMin && !hasMax) return true;

        var equivalentHourlyRate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);
        if (equivalentHourlyRate <= 0) return false;

        if (hasMin && equivalentHourlyRate < criteria.MinSalary!.Value)
            return false;

        if (hasMax && equivalentHourlyRate > criteria.MaxSalary!.Value)
            return false;

        return true;
    }
}
