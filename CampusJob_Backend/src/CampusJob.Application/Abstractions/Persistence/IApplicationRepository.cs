using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.DTOs;

namespace CampusJob.Application.Abstractions.Persistence;

public enum RecruiterCandidateSort
{
    AiScore,
    Newest,
    Oldest,
    Rating,
    Completed
}

public interface IApplicationRepository
{
    Task<Job?> GetForApplicationUpdateAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<OfferMutationSnapshot> GetSeekerOfferMutationSnapshotAsync(string owner, long selectedId, CancellationToken cancellationToken = default) => GetOfferMutationSnapshotAsync(owner, selectedId, cancellationToken);
    Task<IReadOnlyList<Domain.Entities.Application>> GetSeekerApplicationsAsync(string owner, CancellationToken cancellationToken = default) => GetBySeekerIdAsync(owner, cancellationToken);

    Task<Domain.Entities.Application?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<OfferInboxEntry> Items, int TotalCount)> GetMyOffersPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<IReadOnlyList<Domain.Entities.Application>> GetMyOverlappingApplicationsAsync(string owner, DateOnly date,
        TimeSpan start, TimeSpan end, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    // Requires a READ COMMITTED transaction; locks owner, shifts and applications in stable order.
    Task<OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner, long selectedId,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<IReadOnlyList<OfferExpirationCandidateDto>> GetOfferExpirationCandidatesAsync(DateTime nowUtc, int batchSize,
        long afterApplicationId = 0, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetMyApplicationsPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetMyApplicationsPagedAsync(
        string jobSeekerId, ApplicationStatus? status, int pageNumber, int pageSize, long? jobId,
        CancellationToken cancellationToken = default) => jobId is null
            ? GetMyApplicationsPagedAsync(jobSeekerId, status, pageNumber, pageSize, cancellationToken)
            : throw new NotImplementedException("Filtered application history must be implemented by the repository.");
    Task<Domain.Entities.Application?> GetMyApplicationDetailAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    // Requires an active transaction; caller acquires the shared owner lock first.
    Task<Domain.Entities.Application?> GetMyApplicationForUpdateAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<(bool Exists, string? CvSnapshotUrl)> GetMyApplicationCvSnapshotAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default);
    Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default);
    Task<bool> HasConfirmedShiftConflictAsync(string jobSeekerId, DateOnly workDate, TimeSpan startTime, TimeSpan endTime,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, int pageNumber, int pageSize, CancellationToken cancellationToken = default) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, null, false, null, pageNumber, pageSize, cancellationToken);
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize, CancellationToken cancellationToken, long? jobRecurringShiftId) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria, aiScreeningStatus, pageNumber, pageSize, cancellationToken);
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize, CancellationToken cancellationToken, long? jobRecurringShiftId, IReadOnlyCollection<long>? requiredCriterionIds) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria, aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId);
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber, int pageSize, CancellationToken cancellationToken, long? jobRecurringShiftId,
        IReadOnlyCollection<long>? requiredCriterionIds, RecruiterCandidateSort sort,
        CandidateScoringSettings? scoringSettings = null) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
            aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, requiredCriterionIds);
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword,
        IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus,
        int pageNumber, int pageSize, CancellationToken cancellationToken, long? jobRecurringShiftId,
        IReadOnlyCollection<long>? requiredCriterionIds, RecruiterCandidateSort sort,
        CandidateScoringSettings? scoringSettings, IReadOnlyCollection<long> generalCriterionIds,
        IReadOnlyCollection<long>? unscoredCriterionIds = null) =>
        GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
            aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, requiredCriterionIds, sort, scoringSettings);
    Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds,CancellationToken cancellationToken = default);
    Task<Domain.Entities.Application?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default);
    Task<Domain.Entities.Application?> GetApplicationWithShiftAsync(long jobId,long applicationId,CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    /// <summary>Đơn đang chờ trả lời có hạn trong khoảng (now, latestDeadline], phân trang theo mã đơn.</summary>
    Task<IReadOnlyList<Features.Offers.DTOs.OfferReminderScanRow>> GetOfferReminderScanRowsAsync(DateTime nowUtc, DateTime latestDeadlineUtc, int batchSize, long afterApplicationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<bool> HasOutboxEventAsync(string eventKey, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<IReadOnlyList<Domain.Entities.Application>> GetCompletedApplicationsPendingReviewReminderAsync(DateTime completedBeforeUtc,int batchSize = 50,CancellationToken cancellationToken = default) => throw new NotImplementedException();
    // Maintenance reads are detached. The mutation must re-read under the owner/application locks.
    Task<IReadOnlyList<Domain.Entities.Application>> GetConfirmedApplicationsOverdueForCompletionAsync(
        DateTime shiftEndedBeforeUtc, int batchSize = 50, CancellationToken cancellationToken = default,
        long afterApplicationId = 0) => throw new NotImplementedException();
    Task<IReadOnlyList<AiScreeningTask>> ClaimEligibleAiScreeningTasksAsync(string workerId, DateTime nowUtc, TimeSpan leaseDuration, int batchSize = 10, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<Domain.Entities.Application?> GetApplicationForAiScreeningAsync(long applicationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task UpsertApplicationCriteriaResultsAsync(long applicationId, IReadOnlyList<ApplicationCriteriaResult> evaluations, CancellationToken cancellationToken = default) => throw new NotImplementedException();
}
