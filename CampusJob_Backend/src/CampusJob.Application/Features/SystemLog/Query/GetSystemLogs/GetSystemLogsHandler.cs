using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.SystemLog.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogs
{
    public class GetSystemLogsHandler(
    GetSystemLogsValidator validator,
    ISystemLogRepository repository)
    {
        public async Task<Result<SystemLogPageDto>> HandleAsync(GetSystemLogsQuery query, CancellationToken cancellationToken = default)
        {
            validator.Validate(query);
            var rows = await repository.GetSystemLogAsync(
            query.AfterId,
            query.Limit + 1,
            query,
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
