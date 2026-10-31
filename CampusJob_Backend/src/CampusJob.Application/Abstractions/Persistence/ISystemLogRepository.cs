using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface ISystemLogRepository
    {
    Task<IReadOnlyList<SystemLogListItemDto>> GetSystemLogAsync(long? afterId,
        int take,
        SystemLogFilters filters,
        CancellationToken cancellationToken = default);
        Task<SystemLogDetailDto?> GetLogDetailAsync(long id, CancellationToken cancellationToken = default);
        Task<SystemLogReportDto> GetSystemLogReportAsync(
            DateTime fromUtc,
            DateTime toUtcExclusive,
            CancellationToken cancellationToken = default);
        Task WriteAsync(
    SystemLog log,
    CancellationToken cancellationToken = default);
    }
}
