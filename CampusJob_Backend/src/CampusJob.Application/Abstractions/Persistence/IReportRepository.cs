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
        IReadOnlyList<Notification> GetNotificationsForRealtime() => Array.Empty<Notification>();
        Task CreateReportAsync(Report report,CancellationToken cancellationToken = default);
        Task<Report?> GetByIdAsync(long reportId,CancellationToken cancellationToken = default);
        Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId, CancellationToken cancellationToken = default);
        Task<bool> IsTargetOwnedByUserAsync(ReportTargetType targetType, string targetId, string userId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> NotifyManagersNewReportAsync(Report report, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> NotifyReportResolvedAsync(Report report, ReportStatus newStatus, string? managerId, string? managerNote = null, string? actionNote = null, CancellationToken cancellationToken = default);
        Task EnrichTargetTitlesAsync(IReadOnlyList<ReportDto> items, CancellationToken cancellationToken = default);
        Task<ReportApplicationDetailDto?> GetApplicationDetailAsync(long applicationId, CancellationToken cancellationToken = default)
            => Task.FromResult<ReportApplicationDetailDto?>(null);
        Task<ReportReviewDetailDto?> GetReviewDetailAsync(long reviewId, CancellationToken cancellationToken = default)
            => Task.FromResult<ReportReviewDetailDto?>(null);
        Task<bool> IsReviewSubjectAsync(long reviewId, string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        Task<bool> HasUserReportedTargetAsync(ReportTargetType targetType, string targetId, string reporterId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

    }
}
