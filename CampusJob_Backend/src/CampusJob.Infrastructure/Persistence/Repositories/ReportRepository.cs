using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class ReportRepository : IReportRepository
    {
        private readonly CampusJobDbContext _context;
        public ReportRepository(CampusJobDbContext context)
        {
            _context = context;
        }


        public async Task CreateReportAsync(Report report, CancellationToken cancellationToken = default)
        {
           await _context.Reports.AddAsync(report,cancellationToken);
        }

        public Task<Report?> GetByIdAsync(long reportId, CancellationToken cancellationToken = default)
        {
            return _context.Reports
                           .AsTracking()
                           .FirstOrDefaultAsync(r=>r.Id==reportId,cancellationToken);
            
        }
        public async Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default)
        {
            var query = _context.Reports.AsNoTracking();
            if (afterId.HasValue)
                query = query.Where(r => r.Id < afterId.Value);
            if (filters.Status.HasValue)
                query = query.Where(r => r.Status == filters.Status.Value);
            if (reporterId != null)
                query = query.Where(r => r.ReporterId == reporterId);
            if (filters.TargetType.HasValue)
                query = query.Where(r => r.TargetType == filters.TargetType.Value);
            if (filters.TargetId is not null)
            {
                var targetId = filters.TargetId.Trim();
                query = query.Where(r => r.TargetId == targetId);
            }
            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();
                query = query.Where(r => r.Reason.Contains(search));
            }
            if (filters.FromDateUtc.HasValue)
                query = query.Where(r => r.CreatedAtUtc >= filters.FromDateUtc.Value);
            if (filters.ToDateUtc.HasValue)
                query = query.Where(r => r.CreatedAtUtc <= filters.ToDateUtc.Value);
            return await query
                .OrderByDescending(r => r.Id)
                .Take(take)
                 .Select(r => new ReportDto
                 {
                     Id = r.Id,
                     ReporterId = r.ReporterId,
                     TargetType = r.TargetType,
                     TargetId = r.TargetId,
                     Reason = r.Reason,
                     Status = r.Status,
                     CreatedAtUtc = r.CreatedAtUtc
                 })
                .ToListAsync(cancellationToken);
        }

        public async Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId,
            CancellationToken cancellationToken = default)
        {
            if (targetType == ReportTargetType.User)
                return await _context.Users.AnyAsync(u => u.Id == targetId, cancellationToken);
            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return false;
            return targetType switch
            {
                ReportTargetType.Job => await _context.Jobs.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Application => await _context.Applications.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Review => await _context.Reviews.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Post => await _context.Posts.AnyAsync(x => x.Id == id, cancellationToken),
                ReportTargetType.Comment => await _context.PostComments.AnyAsync(x => x.Id == id && !x.IsDeleted, cancellationToken),
                _ => false
            };
        }

       
    }
}
