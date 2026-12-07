using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdateJobVisibilityHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private UpdateJobVisibilityHandler CreateHandler()
    {
        return new UpdateJobVisibilityHandler(_currentUser, _jobRepo, _unitOfWork);
    }

    private static Job CreateSampleJob(
        long jobId = 100,
        string recruiterId = "recruiter_test_1",
        JobStatus status = JobStatus.Open,
        bool isHidden = false,
        JobAiModerationStatus aiStatus = JobAiModerationStatus.Approved,
        JobManagerModerationStatus managerStatus = JobManagerModerationStatus.NotRequired)
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            CategoryId = 1,
            Title = "Nhân viên bán hàng part-time",
            Description = "Mô tả công việc",
            Address = "123 Nguyễn Huệ, Q1, TP HCM",
            Status = status,
            IsHidden = isHidden,
            AiModerationStatus = aiStatus,
            ManagerModerationStatus = managerStatus
        };
    }

    // =========================================================================
    // 1. KIỂM THỬ XÁC THỰC NGƯỜI DÙNG (AUTHENTICATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string? emptyUserId)
    {
        // Arrange
        _currentUser.UserId = emptyUserId;
        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIỂM THỬ TỒN TẠI CỦA TIN ĐĂNG (JOB EXISTENCE)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 9999);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    // =========================================================================
    // 3. KIỂM THỬ QUYỀN SỞ HỮU TÀI NGUYÊN (RESOURCE OWNERSHIP)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter()
    {
        // Arrange
        _currentUser.UserId = "recruiter_A";
        _jobRepo.JobToReturn = CreateSampleJob(jobId: 100, recruiterId: "recruiter_B");
        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    // =========================================================================
    // 4. KIỂM THỬ QUY TẮC CHỐNG LÁCH KIỂM DUYỆT (CANNOT UNHIDE REJECTED JOB)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUnhidingJob_RejectedByAi()
    {
        // Arrange
        var job = CreateSampleJob(
            jobId: 100,
            recruiterId: "recruiter_test_1",
            isHidden: true,
            aiStatus: JobAiModerationStatus.Rejected);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CannotUnhideRejectedJob, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUnhidingJob_RejectedByManager()
    {
        // Arrange
        var job = CreateSampleJob(
            jobId: 100,
            recruiterId: "recruiter_test_1",
            isHidden: true,
            managerStatus: JobManagerModerationStatus.Rejected);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CannotUnhideRejectedJob, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUnhidingJob_RejectedByBothAiAndManager()
    {
        // Arrange
        var job = CreateSampleJob(
            jobId: 100,
            recruiterId: "recruiter_test_1",
            isHidden: true,
            aiStatus: JobAiModerationStatus.Rejected,
            managerStatus: JobManagerModerationStatus.Rejected);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CannotUnhideRejectedJob, ex.ErrorCode);
    }

    [Theory]
    [InlineData(JobAiModerationStatus.Rejected, JobManagerModerationStatus.NotRequired)]
    [InlineData(JobAiModerationStatus.Flagged, JobManagerModerationStatus.Rejected)]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenHidingRejectedJob(
        JobAiModerationStatus aiStatus,
        JobManagerModerationStatus managerStatus)
    {
        // Arrange: Tin đã bị từ chối kiểm duyệt thì không cho phép thao tác ẩn/hiện nữa
        var job = CreateSampleJob(
            jobId: 100,
            recruiterId: "recruiter_test_1",
            isHidden: false,
            aiStatus: aiStatus,
            managerStatus: managerStatus);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
        Assert.False(job.IsHidden);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 5. KIỂM THỬ CHUYỂN ĐỔI TRẠNG THÁI THÀNH CÔNG (SUCCESSFUL TRANSITIONS)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldSuccessfullyHideJob_WhenJobIsCurrentlyVisible()
    {
        // Arrange
        var job = CreateSampleJob(jobId: 100, isHidden: false, status: JobStatus.Open);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(100, result.Value.JobId);
        Assert.Equal(JobStatus.Open, result.Value.Status);
        Assert.True(result.Value.IsHidden);
        Assert.True(job.IsHidden);
        Assert.Equal("Job posting is now hidden from public discovery and will not accept new applications.", result.Value.Message);
        Assert.Equal(1, _jobRepo.UpdateCallCount);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldSuccessfullyUnhideJob_WhenJobIsCurrentlyHiddenAndNotRejected()
    {
        // Arrange
        var job = CreateSampleJob(
            jobId: 100,
            isHidden: true,
            status: JobStatus.Open,
            aiStatus: JobAiModerationStatus.Approved,
            managerStatus: JobManagerModerationStatus.NotRequired);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(100, result.Value.JobId);
        Assert.Equal(JobStatus.Open, result.Value.Status);
        Assert.False(result.Value.IsHidden);
        Assert.False(job.IsHidden);
        Assert.Equal("Job posting visibility has been restored.", result.Value.Message);
        Assert.Equal(1, _jobRepo.UpdateCallCount);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 6. KIỂM THỬ TÍNH BẤT BIẾN / IDEMPOTENT (KHI TRẠNG THÁI KHÔNG THAY ĐỔI)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldNotCallDatabaseUpdate_WhenAlreadyHidden()
    {
        // Arrange
        var job = CreateSampleJob(jobId: 100, isHidden: true);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsHidden);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldNotCallDatabaseUpdate_WhenAlreadyVisible()
    {
        // Arrange
        var job = CreateSampleJob(jobId: 100, isHidden: false);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsHidden);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 7. KIỂM THỬ BẢO TOÀN TRẠNG THÁI JOB STATUS & CHẶN TRẠNG THÁI KHÔNG HỢP LỆ
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldPreserveOriginalJobStatus_WhenTogglingVisibilityOnOpenJob()
    {
        // Arrange
        var job = CreateSampleJob(jobId: 100, isHidden: false, status: JobStatus.Open);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobStatus.Open, result.Value.Status);
        Assert.Equal(JobStatus.Open, job.Status);
    }

    [Theory]
    [InlineData(JobStatus.Draft)]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenJobIsNotOpen(JobStatus nonOpenStatus)
    {
        // Arrange
        var job = CreateSampleJob(jobId: 100, isHidden: false, status: nonOpenStatus);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenAiFlaggedWithoutManagerApproval()
    {
        var job = CreateSampleJob(
            jobId: 100,
            isHidden: true,
            status: JobStatus.Open,
            aiStatus: JobAiModerationStatus.Flagged,
            managerStatus: JobManagerModerationStatus.NotRequired);
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new UpdateJobVisibilityCommand(IsHidden: false, JobId: 100)));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenProjectDeadlinePassed()
    {
        var job = CreateSampleJob(jobId: 100, isHidden: false, status: JobStatus.Open);
        job.JobType = JobType.ProjectDeadline;
        job.Deadline = DateTime.UtcNow.AddMinutes(-10);
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new UpdateJobVisibilityCommand(IsHidden: true, JobId: 100)));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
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
        public Job? UpdatedJob { get; private set; }
        public int UpdateCallCount { get; private set; }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            if (JobToReturn is not null && JobToReturn.Id == id)
                return Task.FromResult<Job?>(JobToReturn);
            return Task.FromResult<Job?>(null);
        }

        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default)
        {
            UpdatedJob = job;
            UpdateCallCount++;
            return Task.CompletedTask;
        }

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<Job>, int)>((new List<Job>(), 0));
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
