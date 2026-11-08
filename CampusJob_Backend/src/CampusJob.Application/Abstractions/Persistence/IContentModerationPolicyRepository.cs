using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IContentModerationPolicyRepository
{
    Task<IReadOnlyList<ModerationRule>> GetActiveAsync(ModerationRuleRuleScope scope, CancellationToken cancellationToken = default);
}
