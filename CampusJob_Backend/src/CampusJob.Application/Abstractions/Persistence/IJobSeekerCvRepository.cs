using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerCvRepository
{
    Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default);
}
