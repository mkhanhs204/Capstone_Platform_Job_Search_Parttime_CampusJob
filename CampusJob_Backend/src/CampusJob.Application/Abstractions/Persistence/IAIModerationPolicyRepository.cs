using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IAIModerationPolicyRepository
    {
        Task<AIModerationSummaryDto> GetSummaryAsync(DateTime nowUtc, CancellationToken cancellationToken = default);

        Task<PaginatedResult<AIModerationPolicyDto>> GetPageAsync(
            string? search,
            ModerationRuleRuleScope? scope,
            bool? isActive,
            ModerationRuleModerationAction? moderationAction,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task AddAsync(
            ModerationRule policy,
            CancellationToken cancellationToken = default);

        Task<ModerationRule?> GetForUpdateAsync(
            long id,
            CancellationToken cancellationToken = default);
    }
}
