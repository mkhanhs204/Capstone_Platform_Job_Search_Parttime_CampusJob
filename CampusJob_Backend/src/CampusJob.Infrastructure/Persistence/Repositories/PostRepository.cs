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
                             AuthorName = p.User.FullName ?? p.User.Username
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
    }
}
