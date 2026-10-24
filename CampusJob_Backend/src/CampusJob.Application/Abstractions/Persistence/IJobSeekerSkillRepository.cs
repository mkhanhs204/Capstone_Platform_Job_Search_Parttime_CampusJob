using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerSkillRepository
{
    Task<IReadOnlyList<Skill>> GetAvailableSkillsAsync(CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Skill>> GetByIdsAsync(
        IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default);

    void Remove(JobSeekerSkill skill);
}
