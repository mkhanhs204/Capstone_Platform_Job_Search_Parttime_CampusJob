using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.SystemLog.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogDetail
{
    public class GetSystemLogDetailHandler(AnalyticsAccessGuard access,
    GetSystemLogDetailValidator validator,
    ISystemLogRepository repository)
    {
        public async Task<Result<SystemLogDetailDto>> HandleAsync(long id, CancellationToken cancellationToken = default)
        {
            await access.RequireAccessAsync(
               adminOnly: true,
               cancellationToken: cancellationToken);
               validator.Validate(id);
               var log = await repository.GetLogDetailAsync(id);
            if (log is null)
                throw new NotFoundException("System log", id);

            return Result<SystemLogDetailDto>.Success(log);
        }
    }
}
