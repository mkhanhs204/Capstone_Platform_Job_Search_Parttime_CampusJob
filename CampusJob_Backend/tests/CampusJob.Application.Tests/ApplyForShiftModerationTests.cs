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
        var store = new ApplyForShiftTestStore();
        store.Shift!.Job.AiModerationStatus = aiStatus;
        store.Shift.Job.ManagerModerationStatus = managerStatus;
        var handler = store.Handler();

        if (allowed)
        {
            var result = await handler.HandleAsync(new(1));
            Assert.True(result.IsSuccess);
            Assert.Equal(1, store.Adds);
            Assert.Equal(1, store.Saves);
        }
        else
        {
            var exception = await Assert.ThrowsAsync<AppException>(() =>
                handler.HandleAsync(new(1)));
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
        var store = new ApplyForShiftTestStore();
        store.Shift!.Job.Status = status;
        store.Shift.Job.IsHidden = hidden;
        store.Shift.Job.ExpiredAtUtc = expired ? store.Now.AddMinutes(-1) : null;

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            store.Handler().HandleAsync(new(1)));

        Assert.Same(ErrorCode.JobNotFound, exception.ErrorCode);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Saves);
    }

}
