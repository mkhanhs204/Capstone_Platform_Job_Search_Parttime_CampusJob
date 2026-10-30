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
        Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take,
            CommunityPostFilters filters, bool canManage, CancellationToken cancellationToken = default);
        Task AddAsync(Post post,CancellationToken cancellationToken = default);

        Task<Post?> GetByIdAsync( long id, CancellationToken cancellationToken = default);
        Task<PostItemDto?> GetPostDetailAsync(long id, bool canManage, CancellationToken cancellationToken = default);
        void DeletePost(Post post);

        Task <PostLike?> GetLikeAsync(long postId,string currentUserId, CancellationToken cancellationToken = default);
        Task AddLikeAsync (PostLike postlike,CancellationToken cancellationToken = default);
        Task EnsureLikeAsync(long postId, string userId, CancellationToken cancellationToken = default);
        void RemoveLike(PostLike postLike);
        Task AddCommentAsync(PostComment comment, CancellationToken cancellationToken = default);
        Task<PostComment?> GetCommentAsync(long postId, long commentId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<PostCommentDto>> GetPostCommentsAsync(long postId, long? afterId, int take, CancellationToken cancellationToken);
    }
}
