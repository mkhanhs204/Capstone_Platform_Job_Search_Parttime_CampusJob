using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class ApplyForShiftModerationTests
{
    [Theory]
    [InlineData(JobAiModerationStatus.Pending, JobManagerModerationStatus.NotRequired, false)]
    [InlineData(JobAiModerationStatus.Pending, JobManagerModerationStatus.Approved, false)]
    [InlineData(JobAiModerationStatus.Approved, JobManagerModerationStatus.NotRequired, true)]
    [InlineData(JobAiModerationStatus.Approved, JobManagerModerationStatus.Approved, true)]
    [InlineData(JobAiModerationStatus.Approved, JobManagerModerationStatus.Pending, false)]
    [InlineData(JobAiModerationStatus.Approved, JobManagerModerationStatus.Rejected, false)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.Pending, false)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.NotRequired, false)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.Approved, true)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.Rejected, false)]
    [InlineData(JobAiModerationStatus.Rejected, JobManagerModerationStatus.Approved, false)]
    public async Task ApplicationsRequirePublicModerationApproval(
        JobAiModerationStatus aiStatus, JobManagerModerationStatus managerStatus, bool allowed)
    {
        var store = new Store();
        store.Shift.Job.AiModerationStatus = aiStatus;
        store.Shift.Job.ManagerModerationStatus = managerStatus;
        var handler = new ApplyForShiftHandler(store, store, store, new());

        if (allowed)
        {
            var result = await handler.HandleAsync(new("seeker", 1, null));
            Assert.True(result.IsSuccess);
            Assert.Equal(1, store.Adds);
            Assert.Equal(1, store.Saves);
        }
        else
        {
            var exception = await Assert.ThrowsAsync<AppException>(() =>
                handler.HandleAsync(new("seeker", 1, null)));
            Assert.Same(ErrorCode.JobNotFound, exception.ErrorCode);
            Assert.Equal(0, store.Adds);
            Assert.Equal(0, store.Saves);
        }
    }

    [Theory]
    [InlineData(JobStatus.Draft, false, false)]
    [InlineData(JobStatus.Closed, false, false)]
    [InlineData(JobStatus.Expired, false, false)]
    [InlineData(JobStatus.Open, true, false)]
    [InlineData(JobStatus.Open, false, true)]
    public async Task ApprovedButNonPublicJobsRejectApplications(JobStatus status, bool hidden, bool expired)
    {
        var store = new Store();
        store.Shift.Job.Status = status;
        store.Shift.Job.IsHidden = hidden;
        store.Shift.Job.ExpiredAtUtc = expired ? DateTime.UtcNow.AddMinutes(-1) : null;

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new ApplyForShiftHandler(store, store, store, new()).HandleAsync(new("seeker", 1, null)));

        Assert.Same(ErrorCode.JobNotFound, exception.ErrorCode);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Saves);
    }

    private sealed class Store : IShiftRepository, IApplicationRepository, IUnitOfWork
    {
        public int Adds { get; private set; }
        public int Saves { get; private set; }
        public JobTimeSlot Shift { get; } = new()
        {
            Id = 1,
            JobId = 10,
            Job = new Job
            {
                Id = 10,
                Status = JobStatus.Open,
                AiModerationStatus = JobAiModerationStatus.Approved
            }
        };

        Task<JobTimeSlot?> IShiftRepository.GetByIdAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult<JobTimeSlot?>(Shift);
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task AddAsync(JobApplication application, CancellationToken cancellationToken)
        {
            Adds++;
            application.Id = 1;
            return Task.CompletedTask;
        }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
        {
            Saves++;
            return Task.FromResult(1);
        }

        Task<JobApplication?> IApplicationRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task UpdateAsync(JobApplication application, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobTimeSlot>> GetByJobIdAsync(long jobId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobTimeSlot>> GetAvailableShiftsByDateAsync(DateOnly date, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task BeginTransactionAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
