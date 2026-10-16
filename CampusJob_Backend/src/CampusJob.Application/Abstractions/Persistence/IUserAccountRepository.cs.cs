using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence
{
    public record UserAccountAccess(
        string Role,
        AccountStatus Status
    );

    public interface IUserAccountRepository
    {
        Task<UserAccountAccess?> GetAccessAsync(
            string userId,
            CancellationToken cancellationToken = default
        );

        Task<PaginatedResult<UserAccountDto>> GetPageAsync(
            string? search,
            string[] allowedRoles,
            AccountStatus? status,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default
        );
    }
}
