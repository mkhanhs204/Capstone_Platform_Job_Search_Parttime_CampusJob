using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerCvRepository
{
    Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    // Requires an active UoW transaction. Serializes CV mutations for this owner across API instances.
    Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    // Marks the current CV record for deletion only; persistence is committed through IUnitOfWork.
    void Remove(JobSeekerCv cv);
}
