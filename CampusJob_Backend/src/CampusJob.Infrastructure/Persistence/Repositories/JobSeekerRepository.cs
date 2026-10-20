using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerRepository : IJobSeekerRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .AsNoTracking()
            .AsSplitQuery()
            .Include(jobSeeker => jobSeeker.User)
            .Include(jobSeeker => jobSeeker.JobSeekerSkills)
                .ThenInclude(jobSeekerSkill => jobSeekerSkill.Skill)
            .Include(jobSeeker => jobSeeker.JobSeekerPortfolioMedia)
            .Include(jobSeeker => jobSeeker.JobSeekerCv)
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }


    public async Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers.AsNoTracking().AnyAsync(js => js.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferredCategories.AsNoTracking().Include(pc => pc.Category)
                                                                            .Where(pc => pc.JobSeekerId == jobSeekerId)
                                                                            .OrderBy(pc => pc.CategoryId)
                                                                            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default)
    {
        if (categoryIds.Count == 0)
        {
            return Array.Empty<Category>();
        }

        return await _dbContext.Categories.AsNoTracking()
                                          .Where(c => categoryIds.Contains(c.Id))
                                          .OrderBy(c => c.Id)
                                          .ToListAsync(cancellationToken);
    }

    public async Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default)
    {
        var existingPref = await _dbContext.JobSeekerPreferences.FirstOrDefaultAsync(p => p.JobSeekerId == preference.JobSeekerId, cancellationToken);

        if (existingPref == null)
        {
            await _dbContext.JobSeekerPreferences.AddAsync(preference, cancellationToken);
        }
        else
        {
            existingPref.ExpectedSalaryMin = preference.ExpectedSalaryMin;
            existingPref.MaxDistanceKm = preference.MaxDistanceKm;
            existingPref.WeightDistance = preference.WeightDistance;
            existingPref.WeightSalary = preference.WeightSalary;
            existingPref.WeightCategory = preference.WeightCategory;
        }

        var existingCategories = await _dbContext.JobSeekerPreferredCategories.Where(pc => pc.JobSeekerId == preference.JobSeekerId).ToListAsync(cancellationToken);

        if (existingCategories.Count > 0)
        {
            _dbContext.JobSeekerPreferredCategories.RemoveRange(existingCategories);
        }

        foreach (var categoryId in preferredCategoryIds.Distinct())
        {
            await _dbContext.JobSeekerPreferredCategories.AddAsync(new JobSeekerPreferredCategory
            {
                JobSeekerId = preference.JobSeekerId,
                CategoryId = categoryId
            }, cancellationToken);


        }

    }


}
