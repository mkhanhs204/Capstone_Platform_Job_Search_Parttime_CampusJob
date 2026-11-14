using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace CampusJob.Infrastructure.Persistence.Repositories
{
    public class PostRepository: IPostRepository
    {
        private readonly CampusJobDbContext _context;
        public PostRepository(CampusJobDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take,
            CommunityPostFilters filters, bool canManage, CancellationToken cancellationToken = default)
        {
            await EnsureUtcSessionAsync(cancellationToken);
            var query = _context.Posts.AsNoTracking();
            if (!canManage)
                query = query.Where(p => !p.IsHidden);
            else if (filters.IsHidden.HasValue)
                query = query.Where(p => p.IsHidden == filters.IsHidden.Value);
            if (afterId.HasValue)
            {
                query = query.Where(p => p.Id<afterId.Value);
            }
            if (filters.Type.HasValue)
                query = query.Where(p => p.Type == filters.Type.Value);
            if (filters.AuthorId is not null)
            {
                var authorId = filters.AuthorId.Trim();
                query = query.Where(p => p.UserId == authorId);
            }
            if (!string.IsNullOrWhiteSpace(filters.Search))
            {
                var search = filters.Search.Trim();
                query = query.Where(p => p.Content.Contains(search) || p.User.Username.Contains(search) ||
                    (p.User.FullName != null && p.User.FullName.Contains(search)));
            }
            if (filters.FromDateUtc.HasValue)
                query = query.Where(p => p.CreatedAtUtc >= filters.FromDateUtc.Value);
            if (filters.ToDateUtc.HasValue)
                query = query.Where(p => p.CreatedAtUtc <= filters.ToDateUtc.Value);
            var items = await query
                         .OrderByDescending(p => p.Id)
                         .Take(take)
                         .Select(p => new PostItemDto
                         {
                             Id = p.Id,
                             Content = p.Content,
                             Type = p.Type,
                             IsHidden = p.IsHidden,
                             ModerationStatus = p.ModerationStatus == PostModerationStatus.Passed ? "PASSED"
                                : p.ModerationStatus == PostModerationStatus.Flagged ? "FLAGGED"
                                : p.ModerationStatus == PostModerationStatus.PendingReview ? "PENDING_REVIEW"
                                : p.ModerationStatus == PostModerationStatus.Hidden ? "HIDDEN" : "NOT_ANALYZED",
                             AiConfidenceScore = p.AiConfidenceScore,
                             AiModerationResultJson = p.AiModerationResultJson,
                             CreatedAtUtc = p.CreatedAtUtc,
                             AuthorId = p.UserId,
                             AuthorName = p.User.FullName ?? p.User.Username,
                             LikeCount =  p.PostLikes.Count(),
                             CommentCount = p.PostComments.Count(comment => !comment.IsDeleted),
        })
                         .ToListAsync(cancellationToken);

            if (items.Count > 0)
            {
                var authorIds = items.Select(i => i.AuthorId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
                var roleMap = await _context.Users
                    .AsNoTracking()
                    .Where(u => authorIds.Contains(u.Id))
                    .Join(_context.Roles.AsNoTracking(), u => u.RoleId, r => r.Id, (u, r) => new { u.Id, r.Name })
                    .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

                var postIds = items.Select(i => i.Id.ToString()).ToList();
                var modActions = await _context.ModerationActions
                    .AsNoTracking()
                    .Where(m => m.ContentType == ModerationActionContentType.Post && postIds.Contains(m.TargetId) && !string.IsNullOrWhiteSpace(m.Reason))
                    .OrderByDescending(m => m.Id)
                    .ToListAsync(cancellationToken);

                var reasonMap = modActions
                    .GroupBy(m => m.TargetId)
                    .ToDictionary(g => g.Key, g => g.First().Reason);

                foreach (var item in items)
                {
                    if (roleMap.TryGetValue(item.AuthorId, out var roleName))
                    {
                        item.AuthorRole = roleName;
                    }
                    if (reasonMap.TryGetValue(item.Id.ToString(), out var mgrReason) && !string.IsNullOrWhiteSpace(mgrReason))
                    {
                        item.ModerationReason = mgrReason;
                    }
                }
            }

            return items;
        }
        public async Task AddAsync(Post post,CancellationToken cancellationToken = default)
        {
            await EnsureUtcSessionAsync(cancellationToken);
            await _context.Posts.AddAsync(post, cancellationToken);
        }

        public async Task<Post?> GetByIdAsync(long id,CancellationToken cancellationToken = default)
        {
            await EnsureUtcSessionAsync(cancellationToken);
            return await _context.Posts
                .AsTracking()
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);
        }

        public async Task<PostItemDto?> GetPostDetailAsync(long id, bool canManage, CancellationToken cancellationToken = default)
        {
            await EnsureUtcSessionAsync(cancellationToken);
            var item = await _context.Posts
                .AsNoTracking()
                .Where(post => post.Id == id && (canManage || !post.IsHidden))
                .Select(post => new PostItemDto
                {
                    Id = post.Id,
                    Content = post.Content,
                    Type = post.Type,
                    IsHidden = post.IsHidden,
                    ModerationStatus = post.ModerationStatus == PostModerationStatus.Passed ? "PASSED"
                        : post.ModerationStatus == PostModerationStatus.Flagged ? "FLAGGED"
                        : post.ModerationStatus == PostModerationStatus.PendingReview ? "PENDING_REVIEW"
                        : post.ModerationStatus == PostModerationStatus.Hidden ? "HIDDEN" : "NOT_ANALYZED",
                    AiConfidenceScore = post.AiConfidenceScore,
                    AiModerationResultJson = post.AiModerationResultJson,
                    CreatedAtUtc = post.CreatedAtUtc,
                    AuthorId = post.UserId,
                    AuthorName = post.User.FullName ?? post.User.Username,
                    LikeCount = post.PostLikes.Count(),
                    CommentCount = post.PostComments.Count(comment => !comment.IsDeleted)
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item != null)
            {
                if (!string.IsNullOrWhiteSpace(item.AuthorId))
                {
                    item.AuthorRole = await _context.Users
                        .AsNoTracking()
                        .Where(u => u.Id == item.AuthorId)
                        .Join(_context.Roles.AsNoTracking(), u => u.RoleId, r => r.Id, (u, r) => r.Name)
                        .FirstOrDefaultAsync(cancellationToken);
                }

                var targetIdStr = id.ToString();
                var mgrReason = await _context.ModerationActions
                    .AsNoTracking()
                    .Where(m => m.ContentType == ModerationActionContentType.Post && m.TargetId == targetIdStr && !string.IsNullOrWhiteSpace(m.Reason))
                    .OrderByDescending(m => m.Id)
                    .Select(m => m.Reason)
                    .FirstOrDefaultAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(mgrReason))
                {
                    item.ModerationReason = mgrReason;
                }
            }

            return item;
        }

        public void DeletePost(Post post)
        {
             _context.Posts.Remove(post);
        }

        private async Task EnsureUtcSessionAsync(CancellationToken cancellationToken)
        {
            if (_context.Database.ProviderName != "Pomelo.EntityFrameworkCore.MySql") return;
            // TIMESTAMP converts through the connection's zone. Keep this scoped community
            // connection in UTC for both materialization and the following UnitOfWork save.
            var connection = _context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await _context.Database.OpenConnectionAsync(cancellationToken);
            if (connection.State != System.Data.ConnectionState.Open)
                return;
            await _context.Database.ExecuteSqlRawAsync("SET time_zone = '+00:00'", cancellationToken);
        }

        public Task<PostLike?> GetLikeAsync(long postid, string currentUserId, CancellationToken cancellationToken = default)
        {
            return _context.PostLikes
                .AsTracking()
                .FirstOrDefaultAsync(
                    like => like.PostId == postid && like.UserId == currentUserId,
                    cancellationToken);
        }

        public async Task AddLikeAsync(PostLike postlike, CancellationToken cancellationToken = default)
        {
            await _context.PostLikes.AddAsync(postlike, cancellationToken);
        }

       
        public void RemoveLike(PostLike postLike)
        {
            _context.PostLikes.Remove(postLike);
        }

        public async Task EnsureLikeAsync(long postId, string userId, CancellationToken cancellationToken = default)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO post_likes (post_id, user_id, created_at)
                VALUES ({postId}, {userId}, UTC_TIMESTAMP())
                ON DUPLICATE KEY UPDATE post_id = post_id
                """,
                cancellationToken);
        }
        public async Task AddCommentAsync(PostComment comment, CancellationToken cancellationToken = default)
        {
            await _context.PostComments.AddAsync(comment, cancellationToken);
        }

        public Task<PostComment?> GetCommentAsync(long postId, long commentId, CancellationToken cancellationToken = default)
        {
            return _context.PostComments.AsTracking().FirstOrDefaultAsync(
                comment => comment.PostId == postId && comment.Id == commentId && !comment.IsDeleted,
                cancellationToken);
        }
        public async Task<IReadOnlyList<PostCommentDto>> GetAllCommentAsync(long postId,CancellationToken cancellation = default)
        {
            return await _context.PostComments.AsNoTracking()
                                        .Where(p => p.PostId == postId&&!p.IsDeleted)
                                        .OrderByDescending(p => p.Id)
                                        .Select(p => new PostCommentDto
                                        {
                                            Id = p.Id,
                                            PostId = p.PostId,
                                            UserId = p.UserId,
                                            UserRole = p.User.Role != null ? p.User.Role.Name : null,
                                            Content = p.Content,
                                            CreatedAtUtc = p.CreatedAtUtc
                                        })
                                        .ToListAsync(cancellation);
                
        }
        public async Task<IReadOnlyList<PostCommentDto>> GetPostCommentsAsync(long postId, long? afterId, int take, CancellationToken cancellationToken)
        {
            var query = _context.PostComments.AsNoTracking().Where(p => p.PostId == postId && !p.IsDeleted);
            if (afterId.HasValue)
            {
                query = query.Where(q => q.Id < afterId.Value);
            }
            return await query.OrderByDescending(c=>c.Id)
                              .Take(take)
                              .Select(c=> new PostCommentDto
                              {
                                  Id = c.Id,
                                  PostId = c.PostId,
                                  UserId = c.UserId,
                                  UserName = c.User.FullName ?? c.User.Username ?? "Thành viên",
                                  UserRole = c.User.Role != null ? c.User.Role.Name : null,
                                  Content = c.Content,
                                  CreatedAtUtc = c.CreatedAtUtc
                              })
                        .ToListAsync(cancellationToken);
       
        }
    }
}
