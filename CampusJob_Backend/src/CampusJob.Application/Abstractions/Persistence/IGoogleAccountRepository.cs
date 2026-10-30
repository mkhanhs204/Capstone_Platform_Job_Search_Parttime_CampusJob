using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IGoogleAccountRepository
{
    Task<User?> GetBySubjectWithRoleAsync(string subject, CancellationToken cancellationToken = default);
    Task<bool> TryLinkAsync(string userId, string subject, CancellationToken cancellationToken = default);
}
