using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetRecruiterCandidateCvAccessHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeStorage _storage = new();

    private GetRecruiterCandidateCvAccessHandler CreateHandler() =>
        new(_currentUser, _jobRepo, _appRepo, _storage);

    [Fact]
    public async Task HandleAsync_ThrowsAuthenticationRequired_WhenUnauthenticated()
    {
        _currentUser.IsAuthenticated = false;

        var ex = await Assert.ThrowsAsync<AppException>(
            () => CreateHandler().HandleAsync(new GetRecruiterCandidateCvAccessQuery(1, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobForbidden_WhenRecruiterDoesNotOwnJob()
    {
        _jobRepo.JobToReturn = new Job { Id = 10, RecruiterId = "other_recruiter" };

        var ex = await Assert.ThrowsAsync<AppException>(
            () => CreateHandler().HandleAsync(new GetRecruiterCandidateCvAccessQuery(10, 20)));

        Assert.Equal(ErrorCode.JobForbidden.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsCvSnapshotNotFound_WhenApplicationHasNoCv()
    {
        _jobRepo.JobToReturn = new Job { Id = 10, RecruiterId = "recruiter_test_1" };
        _appRepo.DetailToReturn = new ApplicationEntity
        {
            Id = 20,
            JobId = 10,
            JobSeekerId = "seeker_1",
            CvSnapshotUrl = null,
        };

        var ex = await Assert.ThrowsAsync<AppException>(
            () => CreateHandler().HandleAsync(new GetRecruiterCandidateCvAccessQuery(10, 20)));

        Assert.Equal(ErrorCode.ApplicationCvSnapshotNotFound.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HandleAsync_ReturnsSignedUrlOwnedBySeeker_WhenAuthorized(bool download)
    {
        _jobRepo.JobToReturn = new Job { Id = 10, RecruiterId = "recruiter_test_1" };
        _appRepo.DetailToReturn = new ApplicationEntity
        {
            Id = 20,
            JobId = 10,
            JobSeekerId = "seeker_1",
            CvSnapshotUrl = "https://res.cloudinary.com/campusjob/raw/upload/cv.pdf",
        };

        var result = await CreateHandler().HandleAsync(
            new GetRecruiterCandidateCvAccessQuery(10, 20, download));

        Assert.True(result.IsSuccess);
        Assert.Equal("https://protected.example/signed-cv", result.Value.AccessUrl);
        Assert.Equal("seeker_1", _storage.CapturedOwner);
        Assert.Equal(download, _storage.CapturedDownload);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_test_1";
        public string? Email => "recruiter@campusjob.test";
        public string? Role => "Recruiter";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public Job? JobToReturn { get; set; }
        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>([]);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>([]);
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>([]);
        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
            string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus,
            int pageNumber, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<Job>, int)>(([], 0));
    }

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public ApplicationEntity? DetailToReturn { get; set; }
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(DetailToReturn);
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
            IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, (double?, int, int, int)>>(new Dictionary<string, (double?, int, int, int)>());
        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>([]);
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>([]);
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(
            long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus,
            int pageNumber, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<ApplicationEntity>, int)>(([], 0));
    }

    private sealed class FakeStorage : IProtectedDocumentStorage
    {
        public string? CapturedOwner { get; private set; }
        public bool CapturedDownload { get; private set; }
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default)
        {
            CapturedOwner = ownerId;
            CapturedDownload = download;
            return Task.FromResult(new ProtectedDocumentAccess("https://protected.example/signed-cv", new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc)));
        }
    }
}
