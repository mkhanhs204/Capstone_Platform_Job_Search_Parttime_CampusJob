using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Application.Features.Analytics;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogs
{
    public class GetSystemLogsHandler(
    AnalyticsAccessGuard access,
    GetSystemLogsValidator validator,
    ISystemLogRepository repository)
    {
        public async Task<Result<SystemLogPageDto>> HandleAsync(GetSystemLogsQuery query, CancellationToken cancellationToken = default)
        {
            await access.RequireAccessAsync(adminOnly: true, cancellationToken: cancellationToken);
            validator.Validate(query);
            var filters = new SystemLogFilters
            {
                Search = query.Search?.Trim(),
                EventType = query.EventType?.Trim(),
                Category = query.Category,
                Level = query.Level,
                FromUtc = query.FromUtc,
                ToUtcExclusive = query.ToUtc
            };
            var rows = await repository.GetSystemLogAsync(
            query.AfterId,
            query.Limit + 1,
            filters,
            cancellationToken);

            var hasMore = rows.Count > query.Limit;
            var items = rows.Take(query.Limit).ToList();
            var response = new SystemLogPageDto
            {
                Items = items,
                HasMore = hasMore,
                NextAfterId = hasMore && items.Count > 0
                ? items.Last().Id
                : null
            };

            return Result<SystemLogPageDto>.Success(response);
        }
    }
    
}
