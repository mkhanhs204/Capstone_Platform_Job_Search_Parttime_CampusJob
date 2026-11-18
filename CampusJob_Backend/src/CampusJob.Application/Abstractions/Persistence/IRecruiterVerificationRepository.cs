using CampusJob.Application.Common.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IRecruiterVerificationRepository
{
    Task<bool> HasPendingRequestAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<RecruiterVerificationRequest?> GetLatestByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecruiterVerificationRequest>> GetHistoryByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<RecruiterVerificationRequest?> GetByIdWithDetailsAsync(long requestId, CancellationToken cancellationToken = default);
    Task<RecruiterVerificationDocument?> GetDocumentWithRequestAsync(long documentId, CancellationToken cancellationToken = default);
    Task AddRequestAsync(RecruiterVerificationRequest request, CancellationToken cancellationToken = default);
    Task<PaginatedResult<RecruiterVerificationRequest>> GetModerationQueueAsync(
        RecruiterVerificationStatus? status,
        RecruiterEmployerType? employerType,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetOpenJobsByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
}
