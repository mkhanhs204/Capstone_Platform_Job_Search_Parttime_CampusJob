using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Domain.Entities;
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

        public async Task<IReadOnlyList<PostListItemDto>> GetCommunityPostsAsync(long? afterId, int take, CancellationToken cancellationToken = default)
        {
            var query = _context.Posts.AsNoTracking().Where(p => !p.IsHidden);
            if (afterId.HasValue)
            {
                query = query.Where(p => p.Id<afterId.Value);
            }
            return await query
                         .OrderByDescending(p => p.Id)
                         .Take(take)
                         .Select(p => new PostListItemDto
                         {
                             Id = p.Id,
                             Content = p.Content,
                             Type = p.Type,
                             CreatedAtUtc = p.CreatedAtUtc,
                             AuthorId = p.UserId,
                             AuthorName = p.User.FullName ?? p.User.Username,
                             LikeCount =  p.PostLikes.Count()
        })
                         .ToListAsync(cancellationToken);
        }
        public async Task AddAsync(Post post,CancellationToken cancellationToken = default)
        {
            await _context.Posts.AddAsync(post, cancellationToken);
        }

        public Task<Post?> GetByIdAsync(long id,CancellationToken cancellationToken = default)
        {
            return _context.Posts
                .AsTracking()
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);
        }

        public void DeletePost(Post post)
        {
             _context.Posts.Remove(post);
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

       
    }
}
