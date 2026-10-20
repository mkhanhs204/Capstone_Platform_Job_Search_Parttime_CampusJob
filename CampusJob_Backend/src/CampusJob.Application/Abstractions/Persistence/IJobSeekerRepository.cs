using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerRepository
{
    Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);


    Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeeekId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default);

    Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default);


}
