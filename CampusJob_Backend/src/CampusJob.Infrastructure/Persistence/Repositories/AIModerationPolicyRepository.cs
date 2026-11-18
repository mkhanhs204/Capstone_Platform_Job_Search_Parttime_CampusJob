using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.AIModerationPolicies.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class AIModerationPolicyRepository : IAIModerationPolicyRepository
    {
        private readonly CampusJobDbContext _context;

        public AIModerationPolicyRepository(CampusJobDbContext context)
        {
            _context = context;
        }

        public async Task<PaginatedResult<AIModerationPolicyDto>> GetPageAsync(
            string? search,
            ModerationRuleRuleScope? scope,
            bool? isActive,
            ModerationRuleModerationAction? moderationAction,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            // 1. Chỉ đọc dữ liệu, không cần theo dõi thay đổi.
            var query = _context.ModerationRules.AsNoTracking();

            // 2. Tìm kiếm theo tên policy.
            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim();
                query = query.Where(rule => rule.RuleName.Contains(keyword));
            }

            // 3. Lọc theo phạm vi nội dung.
            if (scope.HasValue)
            {
                query = query.Where(rule => rule.RuleScope == scope.Value);
            }

            // 4. Lọc theo trạng thái bật/tắt.
            if (isActive.HasValue)
            {
                query = query.Where(rule => rule.IsActive == isActive.Value);
            }

            // 4b. Lọc theo hành động kiểm duyệt.
            if (moderationAction.HasValue)
            {
                query = query.Where(rule => rule.ModerationAction == moderationAction.Value);
            }

            // 5. Đếm tổng số bản ghi sau khi lọc, trước khi phân trang.
            var totalCount = await query.CountAsync(cancellationToken);

            // 6. Lấy dữ liệu của trang được yêu cầu (quy tắc tạo trước đứng trước).
            var policies = await query
                .OrderBy(rule => rule.CreatedAtUtc)
                .ThenBy(rule => rule.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(rule => new
                {
                    rule.Id,
                    rule.RuleName,
                    rule.RuleScope,
                    rule.ConfidenceThreshold,
                    rule.ModerationAction,
                    rule.IsActive,
                    rule.CreatedAtUtc,
                    rule.UpdatedAtUtc
                })
                .ToListAsync(cancellationToken);

            // 7. Chuyển dữ liệu sang DTO sau khi lấy từ database.
            var items = policies.Select(rule => new AIModerationPolicyDto(
                rule.Id,
                rule.RuleName,
                rule.RuleScope switch
                {
                    ModerationRuleRuleScope.Job => "JOB",
                    ModerationRuleRuleScope.Post => "POST",
                    ModerationRuleRuleScope.Comment => "COMMENT",
                    ModerationRuleRuleScope.Review => "REVIEW",
                    ModerationRuleRuleScope.All => "ALL",
                    _ => "UNKNOWN"
                },
                rule.ConfidenceThreshold,
                rule.ModerationAction switch
                {
                    ModerationRuleModerationAction.Flag => "FLAG",
                    ModerationRuleModerationAction.Hide => "HIDE",
                    ModerationRuleModerationAction.PendingReview => "PENDING_REVIEW",
                    _ => "UNKNOWN"
                },
                rule.IsActive,
                rule.CreatedAtUtc,
                rule.UpdatedAtUtc
            )).ToList();

            // 8. Trả danh sách kèm thông tin phân trang.
            return new PaginatedResult<AIModerationPolicyDto>(
                items,
                totalCount,
                pageNumber,
                pageSize);
        }

        public async Task<AIModerationSummaryDto> GetSummaryAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            var policies = _context.ModerationRules.AsNoTracking();
            var total = await policies.CountAsync(cancellationToken);
            var active = await policies.CountAsync(rule => rule.IsActive, cancellationToken);
            var contentActions = _context.ModerationActions.AsNoTracking()
                .Where(action => action.ContentType != ModerationActionContentType.User);
            var start = nowUtc.AddDays(-7);
            var previousStart = nowUtc.AddDays(-14);
            var recent = await contentActions.CountAsync(action => action.CreatedAtUtc >= start && action.CreatedAtUtc <= nowUtc, cancellationToken);
            var previous = await contentActions.CountAsync(action => action.CreatedAtUtc >= previousStart && action.CreatedAtUtc < start, cancellationToken);
            var automated = _context.SystemLogs.AsNoTracking().Where(log => log.EventType == "COMMUNITY_POST_FLAGGED");
            recent += await automated.CountAsync(log => log.CreatedAtUtc >= start && log.CreatedAtUtc <= nowUtc, cancellationToken);
            previous += await automated.CountAsync(log => log.CreatedAtUtc >= previousStart && log.CreatedAtUtc < start, cancellationToken);
            var jobs = _context.Jobs.AsNoTracking();
            var flagged = await jobs.CountAsync(job => job.AiModerationStatus == JobAiModerationStatus.Flagged, cancellationToken);
            var pending = jobs.Where(job => job.ManagerModerationStatus == JobManagerModerationStatus.Pending);
            var pendingCount = await pending.CountAsync(cancellationToken);
            var highConfidence = await pending.CountAsync(job => job.AiConfidenceScore >= 90m, cancellationToken);
            var posts = _context.Posts.AsNoTracking();
            flagged += await posts.CountAsync(post => post.ModerationStatus == PostModerationStatus.Flagged || post.ModerationStatus == PostModerationStatus.PendingReview || post.ModerationStatus == PostModerationStatus.Hidden, cancellationToken);
            pendingCount += await posts.CountAsync(post => post.ModerationStatus == PostModerationStatus.PendingReview, cancellationToken);
            highConfidence += await posts.CountAsync(post => post.ModerationStatus == PostModerationStatus.PendingReview && post.AiConfidenceScore >= 90m, cancellationToken);
            return new(total, active, recent, previous, flagged, pendingCount, highConfidence);
        }

        public async Task AddAsync(ModerationRule policy, CancellationToken cancellationToken = default)
        {
            await _context.ModerationRules.AddAsync(policy, cancellationToken);
        }

        public async Task<ModerationRule?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _context.ModerationRules
                .AsTracking()
                .SingleOrDefaultAsync(
                    policy => policy.Id == id,
                    cancellationToken);
        }
    }
}
