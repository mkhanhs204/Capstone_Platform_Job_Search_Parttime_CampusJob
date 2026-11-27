using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class UpdateJobCriteriaHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly UpdateJobCriteriaValidator _validator = new();
    private readonly JobAiClientStub _aiClient = new();

    [Fact]
    public async Task HandleAsync_ClearsDraftCriteriaAndReturnsSavedChanges_WhenReloadReturnsNoJob()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _jobRepo.ReturnNullOnReload = true;
        var command = CreateValidCommand() with { Criteria = null! };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Empty(job.JobCandidateCriteria);
        Assert.Empty(result.Value.Criteria);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
    }

    private UpdateJobCriteriaHandler CreateHandler()
    {
        return new UpdateJobCriteriaHandler(
            _currentUser,
            _jobRepo,
            _unitOfWork,
            _validator,
            new AnalyzeJobHandler(_aiClient, new()));
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", JobStatus status = JobStatus.Open)
    {
        return new Job
        {
            Id = 100,
            RecruiterId = recruiterId,
            Title = "Gia sư tiếng Anh",
            Description = "Dạy kèm học sinh cấp 2",
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Status = status,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
            ExpiredAtUtc = DateTime.UtcNow.AddDays(10),
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 1, JobId = 100, CriterionName = "TOEIC", CriterionValue = ">= 650", IsRequired = true },
                new() { Id = 2, JobId = 100, CriterionName = "Kinh nghiệm", CriterionValue = ">= 1 năm", IsRequired = false }
            },
            Applications = new List<ApplicationEntity>()
        };
    }

    private static UpdateJobCriteriaCommand CreateValidCommand(long jobId = 100)
    {
        return new UpdateJobCriteriaCommand
        {
            JobId = jobId,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "TOEIC", CriterionValue = ">= 650", IsRequired = true },
                new() { Id = 2, CriterionName = "Kinh nghiệm", CriterionValue = ">= 1 năm", IsRequired = false }
            }
        };
    }

    // =========================================================================
    // 1. AUTHENTICATION & AUTHORIZATION
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(CreateValidCommand()));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsNullOrWhitespace(string? invalidUserId)
    {
        _currentUser.UserId = invalidUserId;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(CreateValidCommand()));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(CreateValidCommand(999)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "recruiter_other");
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(CreateValidCommand()));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    // =========================================================================
    // 2. UNEDITABLE JOB STATUSES (CLOSED & EXPIRED -> 400 BAD REQUEST)
    // =========================================================================

    [Theory]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobIsClosedOrExpired(JobStatus uneditableStatus)
    {
        _jobRepo.JobToReturn = CreateSampleJob(status: uneditableStatus);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(CreateValidCommand()));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
    }

    // =========================================================================
    // 3. FREEZE CRITERIA RULE WHEN APPLICATIONS EXIST (UC-50 A2 -> 409 CONFLICT)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobHasApplicationsAndCriteriaChanged()
    {
        var job = CreateSampleJob();
        job.Applications.Add(new ApplicationEntity { Id = 10, JobId = 100 });
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "IELTS", CriterionValue = ">= 7.0", IsRequired = true }
            }
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCriteriaCannotBeModified, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenJobHasApplicationsAndCriteriaUntouched()
    {
        var job = CreateSampleJob();
        job.Applications.Add(new ApplicationEntity { Id = 10, JobId = 100 });
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand(); // Giữ nguyên tiêu chí

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _unitOfWork.SaveCount); // Không sửa DB
        Assert.Equal(0, _aiClient.Calls); // Không gọi AI
    }

    // =========================================================================
    // 4. CRITERIA MODIFICATION WHEN NO APPLICATIONS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnSuccessDirectly_WhenNoApplicationsAndCriteriaDidNotChange()
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Fact]
    public async Task HandleAsync_ShouldUpdateCriteriaAndTriggerAiModeration_WhenJobIsOpenAndCriteriaChanged()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "IELTS", CriterionValue = ">= 7.5", IsRequired = true }
            }
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Single(job.JobCandidateCriteria);
        Assert.Equal("IELTS", job.JobCandidateCriteria.First().CriterionName);
        Assert.Equal(">= 7.5", job.JobCandidateCriteria.First().CriterionValue);
        Assert.True(job.JobCandidateCriteria.First().IsRequired);
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(1, _aiClient.Calls); // Đã chạy AI Content Moderation
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
    }

    [Theory]
    [InlineData(JobManagerModerationStatus.Rejected, JobAiModerationStatus.Approved)]
    [InlineData(JobManagerModerationStatus.NotRequired, JobAiModerationStatus.Rejected)]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenJobIsRejectedByModeration(
        JobManagerModerationStatus managerStatus,
        JobAiModerationStatus aiStatus)
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = managerStatus;
        job.AiModerationStatus = aiStatus;
        _jobRepo.JobToReturn = job;

        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "IELTS", CriterionValue = ">= 7.5", IsRequired = true }
            }
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(command));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
        Assert.Equal(0, _aiClient.Calls);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(JobManagerModerationStatus.Pending)]
    [InlineData(JobManagerModerationStatus.ChangesRequested)]
    public async Task HandleAsync_ShouldPreservePendingManagerReview_WhenCriteriaEditedUnderModeration(
        JobManagerModerationStatus initialManagerStatus)
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = initialManagerStatus;
        _jobRepo.JobToReturn = job;

        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "IELTS", CriterionValue = ">= 7.5", IsRequired = true }
            }
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
    }

    [Fact]
    public async Task HandleAsync_ShouldClearAiFlaggedHold_WhenFlaggedCriteriaFixedAndAiApproves()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.AiConfidenceScore = 92m;
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        job.IsHidden = true;
        _jobRepo.JobToReturn = job;

        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "Giao tiếp", CriterionValue = "Lịch sự, đúng giờ", IsRequired = true }
            }
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _aiClient.Calls);
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Null(job.AiConfidenceScore);
        Assert.False(job.IsHidden);
    }

    [Fact]
    public async Task HandleAsync_ShouldUpdateCriteriaAndResetModerationToPending_WhenJobIsDraftAndCriteriaChanged()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.AiModerationStatus = JobAiModerationStatus.Approved;
        job.AiConfidenceScore = 90;
        job.AiModerationResultJson = "{}";
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "Kinh nghiệm dạy học", CriterionValue = ">= 2 năm", IsRequired = true }
            }
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Null(job.AiConfidenceScore);
        Assert.Null(job.AiModerationResultJson);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(0, _aiClient.Calls); // Job Draft không gọi AI ngay
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowClearingAllCriteria_WhenJobHasNoApplications()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = new List<JobCriterionInputDto>() // Danh sách rỗng để xóa hết tiêu chí
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Empty(job.JobCandidateCriteria);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowValidationException_WhenCommandIsInvalid()
    {
        var handler = CreateHandler();
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 0, // Invalid JobId
            Criteria = new List<JobCriterionInputDto>()
        };

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task HandleAsync_ShouldBypassAiModerationAndMoveToPending_WhenJobIsChangesRequested()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        _jobRepo.JobToReturn = job;
        _aiClient.Response = new(AiAnalysisStatus.Failed, [], "AI must not be invoked when ChangesRequested.");

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "IELTS", CriterionValue = "6.5 trở lên", IsRequired = true }
            }
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Single(job.JobCandidateCriteria);
        Assert.Equal("IELTS", job.JobCandidateCriteria.First().CriterionName);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowUpdatingCriteria_WhenDraftJobHasPastExpiredAtUtc()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.ExpiredAtUtc = DateTime.UtcNow.AddDays(-3);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { CriterionName = "Kinh nghiệm", CriterionValue = "Ít nhất 6 tháng", IsRequired = true }
            }
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Single(job.JobCandidateCriteria);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
    }

    // =========================================================================
    // FAKE TEST DOUBLES
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_test_1";
        public string? Email { get; set; } = "recruiter@campusjob.test";
        public string? Role { get; set; } = "Recruiter";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public Job? JobToReturn { get; set; }
        public bool ReturnNullOnReload { get; set; }
        private bool _hasLoadedJob;

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            if (ReturnNullOnReload && _hasLoadedJob)
                return Task.FromResult<Job?>(null);

            _hasLoadedJob = true;
            return Task.FromResult(JobToReturn);
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());

        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
            string recruiterId,
            string? keyword,
            JobStatus? status,
            bool? isHidden,
            JobAiModerationStatus? aiModerationStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IReadOnlyList<Job> Items, int TotalCount)>((new List<Job>(), 0));
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
