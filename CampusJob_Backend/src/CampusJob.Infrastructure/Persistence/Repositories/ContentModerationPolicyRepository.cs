using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class ContentModerationPolicyRepository(CampusJobDbContext context) : IContentModerationPolicyRepository
{
    public async Task<IReadOnlyList<ModerationRule>> GetActiveAsync(ModerationRuleRuleScope scope, CancellationToken cancellationToken = default)
    {
        if (scope is not (ModerationRuleRuleScope.Job or ModerationRuleRuleScope.Post))
            return [];

        return await context.ModerationRules.AsNoTracking()
            .Where(rule => rule.IsActive && (rule.RuleScope == scope || rule.RuleScope == ModerationRuleRuleScope.All))
            .OrderBy(rule => rule.Id).ToListAsync(cancellationToken);
    }
}
