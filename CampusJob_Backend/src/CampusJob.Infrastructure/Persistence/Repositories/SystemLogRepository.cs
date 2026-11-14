using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CampusJob.Infrastructure.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public sealed class SystemLogRepository(
        CampusJobDbContext context,
        IServiceScopeFactory scopeFactory,
        ILogger<SystemLogRepository> logger) : ISystemLogRepository
    {
        private IQueryable<SystemLog> ApplyFilters(IQueryable<SystemLog> query, SystemLogFilters filters)
        {
            if (filters.FromUtc.HasValue)
                query = query.Where(log =>
                    log.CreatedAtUtc >= filters.FromUtc.Value);

            if (filters.ToUtcExclusive.HasValue)
                query = query.Where(log =>
                    log.CreatedAtUtc < filters.ToUtcExclusive.Value);

            if (filters.Category.HasValue)
                query = query.Where(log =>
                    log.Category == filters.Category.Value);

            if (filters.Level.HasValue)
                query = query.Where(log =>
                    log.Level == filters.Level.Value);

            if (filters.StatusCode.HasValue)
                query = query.Where(log =>
                    log.StatusCode == filters.StatusCode.Value);

            if (!string.IsNullOrWhiteSpace(filters.EventType))
            {
                var eventType = filters.EventType.Trim();
                query = query.Where(log => log.EventType == eventType);
            }

            if (!string.IsNullOrWhiteSpace(filters.ActorUserId))
            {
                var actorUserId = filters.ActorUserId.Trim();
                query = query.Where(log => log.ActorUserId == actorUserId);
            }

            if (!string.IsNullOrWhiteSpace(filters.TraceId))
            {
                var traceId = filters.TraceId.Trim();
                query = query.Where(log => log.TraceId == traceId);
            }

            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();

                query = query.Where(log =>
                    (log.ActorUserId != null &&
                     log.ActorUserId.Contains(search)) ||
                    (log.ActorDisplayName != null &&
                     log.ActorDisplayName.Contains(search)) ||
                    log.EventType.Contains(search) ||
                    log.Message.Contains(search) ||
                    (log.TraceId != null &&
                     log.TraceId.Contains(search)) ||
                    (log.RequestPath != null &&
                     log.RequestPath.Contains(search)) ||
                    (log.ActorUserId != null &&
                     context.Users.Any(u => u.Id == log.ActorUserId && u.Email.Contains(search))));
            }

            return query;
        }

        private IQueryable<SystemLogListItemDto> ProjectToDto(IQueryable<SystemLog> logsQuery)
        {
            return from log in logsQuery
                   join user in context.Users.AsNoTracking() on log.ActorUserId equals user.Id into userGroup
                   from u in userGroup.DefaultIfEmpty()
                   select new SystemLogListItemDto
                   {
                       Id = log.Id,
                       EventType = log.EventType,
                       Category = log.Category,
                       Level = log.Level,
                       Message = log.Message,
                       ActorUserId = log.ActorUserId,
                       ActorDisplayName = (u != null && !string.IsNullOrEmpty(u.Email)) ? u.Email : log.ActorDisplayName,
                       TraceId = log.TraceId,
                       StatusCode = log.StatusCode,
                       CreatedAtUtc = log.CreatedAtUtc
                   };
        }

        public async Task<IReadOnlyList<SystemLogListItemDto>> GetSystemLogAsync(long? afterId, int take, SystemLogFilters filters, CancellationToken cancellationToken = default)
        {
            var (items, _) = await GetSystemLogWithCursorAsync(afterId, take, filters, cancellationToken);
            return items;
        }

        public async Task<(IReadOnlyList<SystemLogListItemDto> Items, int TotalCount)> GetSystemLogWithCursorAsync(
            long? afterId,
            int take,
            SystemLogFilters filters,
            CancellationToken cancellationToken = default)
        {
            var baseQuery = ApplyFilters(context.SystemLogs.AsNoTracking(), filters);
            var totalCount = await baseQuery.CountAsync(cancellationToken);

            var asc = string.Equals(filters.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
            var query = baseQuery;
            if (afterId.HasValue)
                query = asc
                    ? query.Where(log => log.Id > afterId.Value)
                    : query.Where(log => log.Id < afterId.Value);

            var ordered = asc
                ? query.OrderBy(log => log.Id)
                : query.OrderByDescending(log => log.Id);

            var logsQuery = ordered.Take(take);

            var items = await ProjectToDto(logsQuery).ToListAsync(cancellationToken);
            return (items, totalCount);
        }

        public async Task<(IReadOnlyList<SystemLogListItemDto> Items, int TotalCount)> GetSystemLogPagedAsync(
            int pageNumber,
            int pageSize,
            SystemLogFilters filters,
            CancellationToken cancellationToken = default)
        {
            var baseQuery = ApplyFilters(context.SystemLogs.AsNoTracking(), filters);
            var totalCount = await baseQuery.CountAsync(cancellationToken);

            var asc = string.Equals(filters.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
            var skip = Math.Max(0, (pageNumber - 1) * pageSize);
            var ordered = asc
                ? baseQuery.OrderBy(log => log.Id)
                : baseQuery.OrderByDescending(log => log.Id);

            var logsQuery = ordered
                .Skip(skip)
                .Take(pageSize);

            var items = await ProjectToDto(logsQuery).ToListAsync(cancellationToken);
            return (items, totalCount);
        }

        public Task<SystemLogDetailDto?> GetLogDetailAsync(long id, CancellationToken cancellationToken = default)
        {
            return (from log in context.SystemLogs.AsNoTracking().Where(log => log.Id == id)
                    join user in context.Users.AsNoTracking() on log.ActorUserId equals user.Id into userGroup
                    from u in userGroup.DefaultIfEmpty()
                    select new SystemLogDetailDto
                    {
                        Id = log.Id,
                        ActorUserId = log.ActorUserId,
                        ActorDisplayName = (u != null && !string.IsNullOrEmpty(u.Email)) ? u.Email : log.ActorDisplayName,
                        EventType = log.EventType,
                        Category = log.Category,
                        Level = log.Level,
                        Message = log.Message,
                        Source = log.Source,
                        TraceId = log.TraceId,
                        RequestMethod = log.RequestMethod,
                        RequestPath = log.RequestPath,
                        StatusCode = log.StatusCode,
                        DurationMilliseconds = log.DurationMilliseconds,
                        DetailsJson = log.DetailsJson,
                        CreatedAtUtc = log.CreatedAtUtc
                    })
                    .SingleOrDefaultAsync(cancellationToken);
        }

        public async Task<SystemLogReportDto> GetSystemLogReportAsync(
            DateTime fromUtc,
            DateTime toUtcExclusive,
            CancellationToken cancellationToken = default)
        {
            var logs = context.SystemLogs
                .AsNoTracking()
                .Where(log => log.CreatedAtUtc >= fromUtc &&
                              log.CreatedAtUtc < toUtcExclusive);

            var summary = await logs
                .GroupBy(_ => 1)
                .Select(group => new
                {
                    TotalEvents = group.LongCount(),
                    FailedLogins = group.LongCount(log => log.EventType == "LOGIN_FAILED"),
                    ErrorEvents = group.LongCount(log =>
                        log.Level == SystemLogLevel.Error ||
                        log.Level == SystemLogLevel.Critical),
                    SecurityEvents = group.LongCount(log =>
                        log.Category == SystemLogCategory.Security),
                    DataChanges = group.LongCount(log =>
                        log.Category == SystemLogCategory.DataChange)
                })
                .SingleOrDefaultAsync(cancellationToken);

            var categoryRows = await logs
                .GroupBy(log => log.Category)
                .Select(group => new { Category = group.Key, Count = group.LongCount() })
                .ToListAsync(cancellationToken);

            var levelRows = await logs
                .GroupBy(log => log.Level)
                .Select(group => new { Level = group.Key, Count = group.LongCount() })
                .ToListAsync(cancellationToken);

            var eventTypeRows = await logs
                .GroupBy(log => log.EventType)
                .Select(group => new { EventType = group.Key, Count = group.LongCount() })
                .OrderByDescending(row => row.Count)
                .ThenBy(row => row.EventType)
                .Take(20)
                .ToListAsync(cancellationToken);

            var dailyRows = await logs
                .GroupBy(log => log.CreatedAtUtc.AddHours(7).Date)
                .Select(group => new { Date = group.Key, Count = group.LongCount() })
                .OrderBy(row => row.Date)
                .ToListAsync(cancellationToken);

            return new SystemLogReportDto
            {
                TotalEvents = summary?.TotalEvents ?? 0,
                FailedLogins = summary?.FailedLogins ?? 0,
                ErrorEvents = summary?.ErrorEvents ?? 0,
                SecurityEvents = summary?.SecurityEvents ?? 0,
                DataChanges = summary?.DataChanges ?? 0,
                ByCategory = Enum.GetValues<SystemLogCategory>()
                    .Select(category => new SystemLogReportGroupDto(category.ToString(),
                        categoryRows.FirstOrDefault(row => row.Category == category)?.Count ?? 0))
                    .ToList(),
                ByLevel = Enum.GetValues<SystemLogLevel>()
                    .Select(level => new SystemLogReportGroupDto(level.ToString(),
                        levelRows.FirstOrDefault(row => row.Level == level)?.Count ?? 0))
                    .ToList(),
                TopEventTypes = eventTypeRows
                    .Select(row => new SystemLogReportGroupDto(row.EventType, row.Count))
                    .ToList(),
                DailyTrend = dailyRows
                    .Select(row => new SystemLogDailyReportDto(
                        DateOnly.FromDateTime(row.Date), row.Count))
                    .ToList()
            };
        }
        public Task WriteAsync(
            SystemLog log,
            CancellationToken cancellationToken = default)
            => AuditPersistence.WriteAsync(scopeFactory, logger, log, cancellationToken);
    }
}
