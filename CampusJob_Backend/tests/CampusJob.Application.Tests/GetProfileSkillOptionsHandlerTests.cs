using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

public class GetProfileSkillOptionsHandlerTests
{
    [Fact]
    public async Task HandleAsync_ShouldMapCatalogueInNameOrderAndForwardCancellationToken()
    {
        var skills = new Skill[]
        {
            new() { Id = 3, Name = "Teamwork", Description = null },
            new() { Id = 1, Name = "Communication", Description = "Communicate clearly" },
            new() { Id = 2, Name = "Customer Service", Description = "Support customers" }
        };
        var repository = new FakeSkillRepository(skills);
        var handler = new GetProfileSkillOptionsHandler(new FakeCurrentUser("jobseeker-1", true), repository);
        using var cancellation = new CancellationTokenSource();

        var result = await handler.HandleAsync(new GetProfileSkillOptionsQuery(), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[]
        {
            new SkillOptionDto(1, "Communication", "Communicate clearly"),
            new SkillOptionDto(2, "Customer Service", "Support customers"),
            new SkillOptionDto(3, "Teamwork", null)
        }, result.Value);
        Assert.Equal(1, repository.ReadCalls);
        Assert.Equal(cancellation.Token, repository.CancellationToken);
        Assert.Equal(new long[] { 3, 1, 2 }, skills.Select(skill => skill.Id));
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnSuccessfulEmptyList_WhenCatalogueIsEmpty()
    {
        var repository = new FakeSkillRepository([]);
        var handler = new GetProfileSkillOptionsHandler(new FakeCurrentUser("jobseeker-1", true), repository);

        var result = await handler.HandleAsync(new GetProfileSkillOptionsQuery());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Equal(1, repository.ReadCalls);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("jobseeker-1", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task HandleAsync_ShouldRequireValidIdentity_BeforeReadingCatalogue(
        string? userId, bool isAuthenticated)
    {
        var repository = new FakeSkillRepository([]);
        var handler = new GetProfileSkillOptionsHandler(new FakeCurrentUser(userId, isAuthenticated), repository);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetProfileSkillOptionsQuery()));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, repository.ReadCalls);
    }

    private sealed record FakeCurrentUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakeSkillRepository : IJobSeekerSkillRepository
    {
        private readonly IReadOnlyList<Skill> _skills;

        public FakeSkillRepository(IReadOnlyList<Skill> skills) => _skills = skills;

        public int ReadCalls { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<IReadOnlyList<Skill>> GetAvailableSkillsAsync(CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            CancellationToken = cancellationToken;
            return Task.FromResult(_skills);
        }

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Skill>> GetByIdsAsync(
            IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Remove(JobSeekerSkill skill) => throw new NotSupportedException();
    }
}
