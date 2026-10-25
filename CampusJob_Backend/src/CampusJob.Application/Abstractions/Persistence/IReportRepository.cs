using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IReportRepository
    {
        Task CreateReportAsync(Report report,CancellationToken cancellationToken = default);
        Task<Report?> GetByIdAsync(long reportId,CancellationToken cancellationToken = default);
        Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default);

    }
}
