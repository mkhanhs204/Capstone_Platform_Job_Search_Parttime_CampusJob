using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Abstractions.Persistence
{
    public interface IModerationRepository
    {
        Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(long? afterId, int take,
            ModerationJobFilters filters, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(long? afterId, int take,
             ModerationJobFilters filters, CancellationToken cancellationToken = default);
        Task CreateModerationActionAsync(ModerationAction moderation, CancellationToken cancellationToken = default);
        Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default);
        Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default);
        Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default);
        Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default);
        Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default);
        Task<Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default);
    }
}
