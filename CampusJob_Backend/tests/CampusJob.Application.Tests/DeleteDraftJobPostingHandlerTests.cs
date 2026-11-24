using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class DeleteDraftJobPostingHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeFileStorage _storage = new();

    private DeleteDraftJobPostingHandler CreateHandler() => new(_currentUser, _jobRepo, _storage);

    [Fact]
    public async Task HandleAsync_ShouldThrowAuthenticationRequired_WhenUnauthenticated()
    {
        _currentUser.IsAuthenticated = false;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(10)));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobNotFound_WhenJobDoesNotExist()
    {
        _jobRepo.JobToReturn = null;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(999)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobForbidden_WhenOwnedByAnotherRecruiter()
    {
        _jobRepo.JobToReturn = new Job { Id = 10, RecruiterId = "other_recruiter", Status = JobStatus.Draft };
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(10)));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    [Theory]
    [InlineData(JobStatus.Open)]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldThrowOnlyDraftJobCanBeDeleted_WhenStatusIsNotDraft(JobStatus status)
    {
        _jobRepo.JobToReturn = new Job { Id = 10, RecruiterId = "recruiter_1", Status = status };
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(10)));
        Assert.Equal(ErrorCode.OnlyDraftJobCanBeDeleted, ex.ErrorCode);
        Assert.Null(_jobRepo.DeletedJob);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeleteDraft_WhenOwnedAndDraftStatus()
    {
        var draft = new Job { Id = 42, RecruiterId = "recruiter_1", Status = JobStatus.Draft, Title = "Nháp 1" };
        _jobRepo.JobToReturn = draft;

        var result = await CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(42));

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value.JobId);
        Assert.Same(draft, _jobRepo.DeletedJob);
    }

    [Fact]
    public async Task HandleAsync_ShouldCleanUpStoredCoverImage_AndSwallowStorageErrors_WhenDraftHasCover()
    {
        var draft = new Job
        {
            Id = 43,
            RecruiterId = "recruiter_1",
            Status = JobStatus.Draft,
            CoverImageUrl = "https://cdn.test/draft-cover-43.png"
        };
        _jobRepo.JobToReturn = draft;

        var result = await CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(43));

        Assert.True(result.IsSuccess);
        Assert.Equal("https://cdn.test/draft-cover-43.png", _storage.DeletedFileUrl);

        _storage.ThrowOnDelete = true;
        var secondResult = await CreateHandler().HandleAsync(new DeleteDraftJobPostingCommand(43));
        Assert.True(secondResult.IsSuccess);
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public string? DeletedFileUrl { get; private set; }
        public bool ThrowOnDelete { get; set; }

        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
            => Task.FromResult("https://cdn.test/" + fileName);

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
        {
            if (ThrowOnDelete) throw new IOException("Storage unreachable");
            DeletedFileUrl = fileUrl;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_1";
        public string? Email { get; set; } = "recruiter@campusjob.test";
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public Job? JobToReturn { get; set; }
        public Job? DeletedJob { get; private set; }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteAsync(Job job, CancellationToken cancellationToken = default)
        {
            DeletedJob = job;
            return Task.CompletedTask;
        }
    }
}
