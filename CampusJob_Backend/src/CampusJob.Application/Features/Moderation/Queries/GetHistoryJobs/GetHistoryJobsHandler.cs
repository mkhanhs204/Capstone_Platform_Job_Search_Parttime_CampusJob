using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Common.Validation;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Queries.GetHistoryJobs
{
    public class GetHistoryJobsHandler(IModerationRepository moderation)
    {
        public async Task<Result<ModerationJobsResponseDto>> HandleAsync(
        GetModerationJobsQuery query,
        string currentUserId,
        bool isManager,
        CancellationToken cancellationToken = default)
        {
            AuthenticationRules.RequireUser(currentUserId);
            if (!isManager)
                throw new AppException(ErrorCode.ModerationForbidden);
            if (query.Limit < 1 || query.Limit > 50 || query.AfterId is <= 0)
                throw new AppException(ErrorCode.ModerationPaginationInvalid);
            ListFilterRules.Validate(query, ErrorCode.ModerationFilterInvalid);
            if (ListFilterRules.InvalidId(query.RecruiterId) || query.CategoryId is <= 0 ||
                (query.Status.HasValue && !Enum.IsDefined(query.Status.Value)) ||
                (query.AiModerationStatus.HasValue && !Enum.IsDefined(query.AiModerationStatus.Value)))
                throw new AppException(ErrorCode.ModerationFilterInvalid);

            var rows = await moderation.GetHistoryJobsAsync(
                query.AfterId, query.Limit + 1, query, cancellationToken);
            var items = rows.Take(query.Limit).ToList();
            var hasMore = rows.Count > query.Limit;

            return Result<ModerationJobsResponseDto>.Success(new()
            {
                Items = items,
                HasMore = hasMore,
                NextAfterId = hasMore ? items.Last().Id : null
            });
        }
    }
}
