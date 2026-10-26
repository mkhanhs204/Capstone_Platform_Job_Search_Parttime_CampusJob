using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class ExpireOverdueJobsHandlerTests
{
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private ExpireOverdueJobsHandler CreateHandler()
    {
        return new ExpireOverdueJobsHandler(_jobRepo, _unitOfWork);
    }

    private static Job CreateSampleJob(long id, JobStatus status)
    {
        return new Job
        {
            Id = id,
            RecruiterId = "recruiter_test_1",
            CategoryId = 1,
            Title = $"Job Test {id}",
            Description = "Mô tả công việc",
            Address = "123 Đường Test, Hà Nội",
            Status = status,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired
        };
    }

    // =========================================================================
    // 1. KIỂM THỬ KHI KHÔNG CÓ TIN NÀO QUÁ HẠN (EMPTY LIST / NO-OP)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnSuccessWithZero_AndNotSaveChanges_WhenNoOverdueJobsFound()
    {
        // Arrange
        _jobRepo.OverdueJobsToReturn = new List<Job>();
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 2. KIỂM THỬ KHI CÓ TIN OPEN QUÁ HẠN (SUCCESSFUL EXPIRATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldTransitionOpenJobsToExpired_AndSaveChanges_WhenOverdueJobsExist()
    {
        // Arrange
        var job1 = CreateSampleJob(1, JobStatus.Open);
        var job2 = CreateSampleJob(2, JobStatus.Open);
        _jobRepo.OverdueJobsToReturn = new List<Job> { job1, job2 };
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        Assert.Equal(JobStatus.Expired, job1.Status);
        Assert.Equal(JobStatus.Expired, job2.Status);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 3. KIỂM THỬ BẢO VỆ CHỈ ĐỔI TIN "OPEN" (DEFENSIVE PROGRAMMING - SDD III.3.3)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldOnlyTransitionJobsWithOpenStatus_AndPreserveOtherStatuses()
    {
        // Arrange
        var openJob = CreateSampleJob(1, JobStatus.Open);
        var draftJob = CreateSampleJob(2, JobStatus.Draft);
        var closedJob = CreateSampleJob(3, JobStatus.Closed);
        var alreadyExpiredJob = CreateSampleJob(4, JobStatus.Expired);

        _jobRepo.OverdueJobsToReturn = new List<Job> { openJob, draftJob, closedJob, alreadyExpiredJob };
        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value);

        // Chỉ có tin OPEN chuyển sang EXPIRED
        Assert.Equal(JobStatus.Expired, openJob.Status);

        // Các tin còn lại không bị ghi đè nhầm trạng thái
        Assert.Equal(JobStatus.Draft, draftJob.Status);
        Assert.Equal(JobStatus.Closed, closedJob.Status);
        Assert.Equal(JobStatus.Expired, alreadyExpiredJob.Status);

        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
    }

    // =========================================================================
    // 4. KIỂM THỬ TRUYỀN THỜI GIAN HIỆN TẠI (NOW UTC TIMESTAMP)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldPassCurrentUtcTimestamp_ToJobRepository()
    {
        // Arrange
        var beforeUtc = DateTime.UtcNow;
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync();
        var afterUtc = DateTime.UtcNow;

        // Assert
        Assert.NotNull(_jobRepo.CapturedNowUtc);
        Assert.True(_jobRepo.CapturedNowUtc.Value >= beforeUtc);
        Assert.True(_jobRepo.CapturedNowUtc.Value <= afterUtc);
    }

    // =========================================================================
    // 5. KIỂM THỬ TRUYỀN DẪN CANCELLATION TOKEN (CANCELLATION TOKEN PROPAGATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldPassCancellationToken_ToRepositoryAndUnitOfWork()
    {
        // Arrange
        var job = CreateSampleJob(1, JobStatus.Open);
        _jobRepo.OverdueJobsToReturn = new List<Job> { job };

        using var cts = new CancellationTokenSource();
        var expectedToken = cts.Token;
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(expectedToken);

        // Assert
        Assert.Equal(expectedToken, _jobRepo.CapturedCancellationToken);
        Assert.Equal(expectedToken, _unitOfWork.CapturedCancellationToken);
    }

    // =========================================================================
    // 6. KIỂM THỬ XỬ LÝ LỖI (EXCEPTION PROPAGATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldPropagateException_WhenRepositoryFails()
    {
        // Arrange
        _jobRepo.ThrowOnGetOverdue = true;
        var handler = CreateHandler();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync());
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldPropagateException_WhenUnitOfWorkFails()
    {
        // Arrange
        var job = CreateSampleJob(1, JobStatus.Open);
        _jobRepo.OverdueJobsToReturn = new List<Job> { job };
        _unitOfWork.ThrowOnSaveChanges = true;
        var handler = CreateHandler();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync());
    }

    // =========================================================================
    // FAKE TEST DOUBLES
    // =========================================================================

    private sealed class FakeJobRepository : IJobRepository
    {
        public List<Job> OverdueJobsToReturn { get; set; } = new();
        public bool ThrowOnGetOverdue { get; set; }
        public DateTime? CapturedNowUtc { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            CapturedNowUtc = nowUtc;
            CapturedCancellationToken = cancellationToken;

            if (ThrowOnGetOverdue)
                throw new InvalidOperationException("Simulated database failure when querying overdue jobs.");

            return Task.FromResult<IReadOnlyList<Job>>(OverdueJobsToReturn);
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<Job>, int)>((new List<Job>(), 0));
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public bool ThrowOnSaveChanges { get; set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            CapturedCancellationToken = cancellationToken;

            if (ThrowOnSaveChanges)
                throw new InvalidOperationException("Simulated database failure during SaveChangesAsync.");

            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
