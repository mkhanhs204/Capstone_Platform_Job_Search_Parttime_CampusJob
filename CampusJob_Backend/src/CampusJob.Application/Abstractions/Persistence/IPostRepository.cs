using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IPostRepository
    {
        Task<IReadOnlyList<PostListItemDto>> GetCommunityPostsAsync(long? afterId, int take, CancellationToken cancellationToken=default);
        Task AddAsync(Post post,CancellationToken cancellationToken = default);

        Task<Post?> GetByIdAsync( long id, CancellationToken cancellationToken = default);
    }
}
