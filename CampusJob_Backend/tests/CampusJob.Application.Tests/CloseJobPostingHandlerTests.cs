using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class CloseJobPostingHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private CloseJobPostingHandler CreateHandler()
    {
        return new CloseJobPostingHandler(_currentUser, _jobRepo, _unitOfWork);
    }

    private static Job CreateSampleJob(
        long jobId = 100,
        string recruiterId = "recruiter_test_1",
        JobStatus status = JobStatus.Open)
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            CategoryId = 1,
            Title = "Nhan vien phuc vu part-time",
            Description = "Mo ta cong viec phuc vu",
            Address = "123 Nguyen Hue, Q1, TP HCM",
            Status = status,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired
        };
    }

    // =========================================================================
    // 1. KIEM THU XAC THUC NGUOI DUNG (AUTHENTICATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 100);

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
        var command = new CloseJobPostingCommand(JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIEM THU TON TAI CUA TIN DANG (JOB EXISTENCE)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 9999);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    // =========================================================================
    // 3. KIEM THU QUYEN SO HUU TAI NGUYEN (RESOURCE OWNERSHIP)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter()
    {
        // Arrange
        _currentUser.UserId = "recruiter_A";
        _jobRepo.JobToReturn = CreateSampleJob(jobId: 100, recruiterId: "recruiter_B");
        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    // =========================================================================
    // 4. KIEM THU TRANG THAI TIN (ONLY OPEN JOBS CAN BE CLOSED)
    // =========================================================================

    [Theory]
    [InlineData(JobStatus.Draft)]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobIsNotOpen(JobStatus nonOpenStatus)
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(jobId: 100, recruiterId: "recruiter_test_1", status: nonOpenStatus);
        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.OnlyOpenJobCanBeClosed, ex.ErrorCode);
    }

    // =========================================================================
    // 5. KIEM THU CHAN DONG TIN KHI DANG BI TAM GIU KIEM DUYET (CHANGES REQUESTED / PENDING / REJECTED)
    // =========================================================================

    [Theory]
    [InlineData(JobManagerModerationStatus.ChangesRequested)]
    [InlineData(JobManagerModerationStatus.Pending)]
    [InlineData(JobManagerModerationStatus.Rejected)]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobRequiresChangesOrModerated(JobManagerModerationStatus managerStatus)
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        var job = CreateSampleJob(jobId: 100, recruiterId: "recruiter_test_1", status: JobStatus.Open);
        job.ManagerModerationStatus = managerStatus;
        _jobRepo.JobToReturn = job;
        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 100);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CannotCloseModeratedJob, ex.ErrorCode);
    }

    [Theory]
    [InlineData(JobAiModerationStatus.Pending)]
    [InlineData(JobAiModerationStatus.Rejected)]
    public async Task HandleAsync_ShouldThrowCannotCloseModeratedJob_WhenAiModerationPendingOrRejected(JobAiModerationStatus aiStatus)
    {
        _currentUser.UserId = "recruiter_test_1";
        var job = CreateSampleJob(jobId: 100, recruiterId: "recruiter_test_1", status: JobStatus.Open);
        job.AiModerationStatus = aiStatus;
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(new CloseJobPostingCommand(JobId: 100)));
        Assert.Equal(ErrorCode.CannotCloseModeratedJob, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowOnlyOpenJobCanBeClosed_WhenOpenJobExpiredByTime()
    {
        _currentUser.UserId = "recruiter_test_1";
        var job = CreateSampleJob(jobId: 100, recruiterId: "recruiter_test_1", status: JobStatus.Open);
        job.ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5);
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(new CloseJobPostingCommand(JobId: 100)));
        Assert.Equal(ErrorCode.OnlyOpenJobCanBeClosed, ex.ErrorCode);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
    }

    // =========================================================================
    // 6. KIEM THU DONG TIN THANH CONG (SUCCESSFUL CLOSE)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldCloseJobSuccessfully_WhenJobIsOpenAndOwner()
    {
        // Arrange
        const string recruiterId = "recruiter_test_1";
        _currentUser.UserId = recruiterId;
        var existingJob = CreateSampleJob(jobId: 100, recruiterId: recruiterId, status: JobStatus.Open);
        _jobRepo.JobToReturn = existingJob;

        var handler = CreateHandler();
        var command = new CloseJobPostingCommand(JobId: 100);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(100, result.Value.JobId);
        Assert.Equal(JobStatus.Closed, result.Value.Status);
        Assert.Equal(JobStatus.Closed, existingJob.Status);

        Assert.NotNull(_jobRepo.UpdatedJob);
        Assert.Equal(JobStatus.Closed, _jobRepo.UpdatedJob.Status);
        Assert.True(_unitOfWork.CommitCallCount > 0);
    }

    [Fact]
    public async Task HandleAsync_ShouldResetIsHiddenToFalse_WhenClosingHiddenOpenJob()
    {
        const string recruiterId = "recruiter_test_1";
        _currentUser.UserId = recruiterId;
        var existingJob = CreateSampleJob(jobId: 100, recruiterId: recruiterId, status: JobStatus.Open);
        existingJob.IsHidden = true;
        _jobRepo.JobToReturn = existingJob;

        var result = await CreateHandler().HandleAsync(new CloseJobPostingCommand(JobId: 100));

        Assert.True(result.IsSuccess);
        Assert.Equal(JobStatus.Closed, existingJob.Status);
        Assert.False(existingJob.IsHidden);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowOnlyOpenJobCanBeClosed_WhenProjectDeadlinePassed()
    {
        const string recruiterId = "recruiter_test_1";
        _currentUser.UserId = recruiterId;
        var existingJob = CreateSampleJob(jobId: 100, recruiterId: recruiterId, status: JobStatus.Open);
        existingJob.JobType = JobType.ProjectDeadline;
        existingJob.Deadline = DateTime.UtcNow.AddMinutes(-10);
        _jobRepo.JobToReturn = existingJob;

        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(new CloseJobPostingCommand(JobId: 100)));
        Assert.Equal(ErrorCode.OnlyOpenJobCanBeClosed, ex.ErrorCode);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobHasActiveOffers()
    {
        const string recruiterId = "recruiter_test_1";
        _currentUser.UserId = recruiterId;
        _jobRepo.JobToReturn = CreateSampleJob(jobId: 100, recruiterId: recruiterId, status: JobStatus.Open);
        _jobRepo.HasActiveOffers = true;

        var handler = CreateHandler();
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new CloseJobPostingCommand(JobId: 100)));

        Assert.Equal(ErrorCode.CannotCloseJobWithActiveOffers, ex.ErrorCode);
        Assert.Equal(0, _jobRepo.UpdateCallCount);
        Assert.Equal(0, _unitOfWork.CommitCallCount);
        Assert.True(_unitOfWork.RollbackCallCount > 0);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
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
        public bool HasActiveOffers { get; set; }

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

        public Task<bool> HasActiveOffersForJobForUpdateAsync(long jobId, DateTime nowUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(HasActiveOffers);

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
        public int CommitCallCount { get; private set; }
        public int RollbackCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) { CommitCallCount++; return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { RollbackCallCount++; return Task.CompletedTask; }
    }
}
