using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class GoogleAccountRepository(CampusJobDbContext context) : IGoogleAccountRepository
{
    public Task<User?> GetBySubjectWithRoleAsync(string subject, CancellationToken cancellationToken = default)
        => context.Users.Include(user => user.Role).SingleOrDefaultAsync(user => user.GoogleSubject == subject, cancellationToken);

    public async Task<bool> TryLinkAsync(string userId, string subject, CancellationToken cancellationToken = default)
    {
        try
        {
            // Conditional update prevents two Google identities from overwriting the same account.
            return await context.Users.Where(user => user.Id == userId
                    && (user.GoogleSubject == null || user.GoogleSubject == subject))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(user => user.GoogleSubject, subject)
                    .SetProperty(user => user.UpdatedAtUtc, DateTime.UtcNow), cancellationToken) == 1;
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            throw new AppException(ErrorCode.GoogleAccountAlreadyLinked);
        }
    }
}
