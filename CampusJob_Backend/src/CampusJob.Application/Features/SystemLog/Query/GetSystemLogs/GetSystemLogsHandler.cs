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
                ToUtcExclusive = query.ToUtc,
                SortDir = query.SortDir?.Trim().ToLowerInvariant()
            };

            int effectivePageSize = query.PageSize ?? query.Limit;
            if (effectivePageSize < 1) effectivePageSize = 20;

            if (query.AfterId.HasValue)
            {
                var (rows, total) = await repository.GetSystemLogWithCursorAsync(
                    query.AfterId,
                    effectivePageSize + 1,
                    filters,
                    cancellationToken);

                var hasMore = rows.Count > effectivePageSize;
                var items = rows.Take(effectivePageSize).ToList();
                var response = new SystemLogPageDto
                {
                    Items = items,
                    HasMore = hasMore,
                    NextAfterId = hasMore && items.Count > 0 ? items.Last().Id : null,
                    TotalCount = total,
                    PageNumber = 1,
                    PageSize = effectivePageSize
                };

                return Result<SystemLogPageDto>.Success(response);
            }
            else
            {
                int pageNumber = query.PageNumber ?? 1;
                if (pageNumber < 1) pageNumber = 1;

                var (items, total) = await repository.GetSystemLogPagedAsync(
                    pageNumber,
                    effectivePageSize,
                    filters,
                    cancellationToken);

                var hasMore = (pageNumber * effectivePageSize) < total;
                var response = new SystemLogPageDto
                {
                    Items = items,
                    HasMore = hasMore,
                    NextAfterId = hasMore && items.Count > 0 ? items.Last().Id : null,
                    TotalCount = total,
                    PageNumber = pageNumber,
                    PageSize = effectivePageSize
                };

                return Result<SystemLogPageDto>.Success(response);
            }
        }
    }
}
