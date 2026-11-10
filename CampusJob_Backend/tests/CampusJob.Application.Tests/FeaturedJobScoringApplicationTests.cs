using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Tests;

public class FeaturedJobScoringApplicationTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);

    [Fact]
    public async Task RecalculateFeaturedScores_ShouldProcessMultipleBatchesAndResetIneligibleJobs()
    {
        var now = DateTime.UtcNow;
        var repo = new FakeScoringJobRepository();
        for (int i = 1; i <= 60; i++)
        {
            repo.Inputs.Add(new FeaturedScoreInputDto(
                JobId: i,
                Urgent: i % 2 == 0,
                CreatedAtUtc: now.AddHours(-2),
                ValidApplicationCount: 3,
                SaveCount: 2,
                ViewCount: 10,
                HasAvailableShift: true,
                RecruiterIsVerified: true,
                ConfirmedReportCount: 0,
                PendingReportCount: 0));
        }

        var options = new FeaturedJobScoringOptions { BatchSize = 50 }; // Clamped minimum is 50 -> 2 batches (50 + 10)
        var handler = new RecalculateFeaturedScoresHandler(repo, options);

        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(60, result.Value);
        Assert.Equal(2, repo.BatchFetchCallCount);
        Assert.Equal(60, repo.UpdatedScores.Count);
        Assert.True(repo.ResetIneligibleCalled);
        Assert.All(repo.UpdatedScores.Values, score => Assert.True(score > 0));
    }

    [Fact]
    public async Task GetJobDetail_FirstView_ShouldIncrementViewCountAndCacheKey()
    {
        var repo = new FakeScoringJobRepository { JobDetail = CreateOpenPublicJob(101, "recruiter-1") };
        var cache = new FakeCacheService();
        var user = new FakeUser("seeker-1", true);
        var handler = new GetJobDetailHandler(repo, user, cache, new FeaturedJobScoringOptions());

        var result = await handler.HandleAsync(new GetJobDetailQuery(101, "u:seeker-1"));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, repo.IncrementedViewCounts.GetValueOrDefault(101));
        Assert.True(await cache.ExistsAsync("jobview:101:u:seeker-1"));
    }

    [Fact]
    public async Task GetJobDetail_DuplicateViewWithin24Hours_ShouldNotIncrementAgain()
    {
        var repo = new FakeScoringJobRepository { JobDetail = CreateOpenPublicJob(101, "recruiter-1") };
        var cache = new FakeCacheService();
        var user = new FakeUser("seeker-1", true);
        var handler = new GetJobDetailHandler(repo, user, cache, new FeaturedJobScoringOptions());

        await handler.HandleAsync(new GetJobDetailQuery(101, "u:seeker-1"));
        await handler.HandleAsync(new GetJobDetailQuery(101, "u:seeker-1"));

        Assert.Equal(1, repo.IncrementedViewCounts.GetValueOrDefault(101));
    }

    [Fact]
    public async Task GetJobDetail_WhenViewedByJobOwner_ShouldNotIncrementViewCount()
    {
        var repo = new FakeScoringJobRepository { JobDetail = CreateOpenPublicJob(101, "recruiter-owner") };
        var cache = new FakeCacheService();
        var ownerUser = new FakeUser("recruiter-owner", true);
        var handler = new GetJobDetailHandler(repo, ownerUser, cache, new FeaturedJobScoringOptions());

        await handler.HandleAsync(new GetJobDetailQuery(101, "u:recruiter-owner"));

        Assert.Equal(0, repo.IncrementedViewCounts.GetValueOrDefault(101));
    }

    [Fact]
    public async Task GetJobDetail_WhenCacheThrows_ShouldStillReturnJobDetailSuccessfully()
    {
        var repo = new FakeScoringJobRepository { JobDetail = CreateOpenPublicJob(101, "recruiter-1") };
        var throwingCache = new FakeCacheService { ThrowOnAccess = true };
        var user = new FakeUser("seeker-1", true);
        var handler = new GetJobDetailHandler(repo, user, throwingCache, new FeaturedJobScoringOptions());

        var result = await handler.HandleAsync(new GetJobDetailQuery(101, "u:seeker-1"));

        Assert.True(result.IsSuccess);
        Assert.Equal(101, result.Value.Id);
        Assert.Equal(0, repo.IncrementedViewCounts.GetValueOrDefault(101));
    }

    private static Job CreateOpenPublicJob(long id, string recruiterId) => new()
    {
        Id = id,
        Title = "Tutor Part-time",
        Description = "Teach math",
        Address = "District 1",
        Location = GeoFactory.CreatePoint(new Coordinate(106.7, 10.7)),
        Status = JobStatus.Open,
        IsHidden = false,
        AiModerationStatus = JobAiModerationStatus.Approved,
        ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
        CreatedAtUtc = DateTime.UtcNow.AddHours(-1),
        RecruiterId = recruiterId,
        Category = new Category { Id = 1, Name = "Education" },
        Recruiter = new Recruiter { Id = recruiterId, CompanyName = "Math Center" }
    };

    private sealed class FakeUser(string? userId, bool isAuthenticated) : ICurrentUser
    {
        public string? UserId => userId;
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => isAuthenticated;
    }

    private sealed class FakeCacheService : ICacheService
    {
        private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
        public bool ThrowOnAccess { get; set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            _keys.Add(key);
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _keys.Remove(key);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        {
            if (ThrowOnAccess) throw new InvalidOperationException("Redis unavailable");
            return Task.FromResult(_keys.Contains(key));
        }
    }

    private sealed class FakeScoringJobRepository : IJobRepository
    {
        public List<FeaturedScoreInputDto> Inputs { get; } = new();
        public Dictionary<long, double> UpdatedScores { get; } = new();
        public Dictionary<long, int> IncrementedViewCounts { get; } = new();
        public int BatchFetchCallCount { get; private set; }
        public bool ResetIneligibleCalled { get; private set; }
        public Job? JobDetail { get; set; }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(JobDetail?.Id == id ? JobDetail : null);

        public Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(JobDetail?.Id == id ? JobDetail : null);

        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());

        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());

        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<FeaturedScoreInputDto>> GetFeaturedScoreInputsAsync(
            DateTime nowUtc, long afterId, int batchSize, CancellationToken cancellationToken = default)
        {
            BatchFetchCallCount++;
            var batch = Inputs
                .Where(x => x.JobId > afterId)
                .OrderBy(x => x.JobId)
                .Take(batchSize)
                .ToList();
            return Task.FromResult<IReadOnlyList<FeaturedScoreInputDto>>(batch);
        }

        public Task UpdateFeaturedScoresAsync(
            IReadOnlyDictionary<long, double> scores, DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            foreach (var (id, score) in scores)
            {
                UpdatedScores[id] = score;
            }
            return Task.CompletedTask;
        }

        public Task<int> ResetIneligibleFeaturedScoresAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            ResetIneligibleCalled = true;
            return Task.FromResult(0);
        }

        public Task IncrementViewCountAsync(long jobId, CancellationToken cancellationToken = default)
        {
            IncrementedViewCounts[jobId] = IncrementedViewCounts.GetValueOrDefault(jobId) + 1;
            return Task.CompletedTask;
        }
    }
}
