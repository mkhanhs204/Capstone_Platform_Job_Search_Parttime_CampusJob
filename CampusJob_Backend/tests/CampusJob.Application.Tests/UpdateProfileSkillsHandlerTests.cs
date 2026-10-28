using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class UpdateProfileSkillsHandlerTests
{
    [Fact]
    public async Task HandleAsync_ShouldAddRemoveAndUpdateInOneSave_WithoutReplacingRetainedEntity()
    {
        var store = new FakeStore();
        var retained = store.Profile.JobSeekerSkills.Single(skill => skill.SkillId == 2);
        using var cancellation = new CancellationTokenSource();

        var result = await Handler(store).HandleAsync(new([
            new(2, ProficiencyLevel.Advanced), new(3, null)]), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] {
            new ProfileSkillDto(3, "Communication", null),
            new ProfileSkillDto(2, "Teamwork", ProficiencyLevel.Advanced)
        }, result.Value);
        Assert.Same(retained, store.Profile.JobSeekerSkills.Single(skill => skill.SkillId == 2));
        Assert.Equal(ProficiencyLevel.Advanced, retained.ProficiencyLevel);
        Assert.All(store.Profile.JobSeekerSkills, skill => Assert.Equal("owner", skill.JobSeekerId));
        Assert.Equal(1, Assert.Single(store.Removed).SkillId);
        Assert.Equal(1, store.SaveCalls);
        Assert.Equal("owner", store.RequestedUserId);
        Assert.Equal(new long[] { 2, 3 }, store.RequestedIds.Order());
        Assert.All(store.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Equal("Keep introduction", store.Profile.SelfIntroduction);
        Assert.Equal(ProfileVisibility.Hidden, store.Profile.ProfileVisibility);
        Assert.Equal(3, store.Catalogue.Count);
    }

    [Fact]
    public async Task HandleAsync_ShouldClearAllSkills_WhenListIsEmpty()
    {
        var store = new FakeStore();
        var result = await Handler(store).HandleAsync(new([]));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Empty(store.Profile.JobSeekerSkills);
        Assert.Equal(2, store.Removed.Count);
        Assert.Equal(1, store.SaveCalls);
        Assert.Empty(store.RequestedIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowRepeatedReplacementAndClearingProficiency()
    {
        var store = new FakeStore();
        var retained = store.Profile.JobSeekerSkills.Single(skill => skill.SkillId == 2);
        var handler = Handler(store);
        var command = new UpdateProfileSkillsCommand([new(2)]);

        var first = await handler.HandleAsync(command);
        var second = await handler.HandleAsync(command);

        Assert.Equal(first.Value, second.Value);
        Assert.Same(retained, Assert.Single(store.Profile.JobSeekerSkills));
        Assert.Null(retained.ProficiencyLevel);
        Assert.Single(store.Removed);
        Assert.Equal(2, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldRejectUnknownSkillWithoutAnyMutation()
    {
        var store = new FakeStore();
        var before = Snapshot(store);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store).HandleAsync(new([new(2, ProficiencyLevel.Advanced), new(999)])));

        Assert.Same(ErrorCode.ProfileSkillNotInCatalogue, exception.ErrorCode);
        Assert.Equal(before, Snapshot(store));
        Assert.Empty(store.Removed);
        Assert.Equal(0, store.SaveCalls);
    }

    public static IEnumerable<object[]> InvalidCommands()
    {
        yield return [new UpdateProfileSkillsCommand(null!), 2024];
        yield return [new UpdateProfileSkillsCommand([null!]), 2025];
        yield return [new UpdateProfileSkillsCommand([new(0)]), 2025];
        yield return [new UpdateProfileSkillsCommand([new(-1)]), 2025];
        yield return [new UpdateProfileSkillsCommand([new(2), new(2, ProficiencyLevel.Advanced)]), 2026];
        yield return [new UpdateProfileSkillsCommand([new(2, (ProficiencyLevel)(-1))]), 2027];
        yield return [new UpdateProfileSkillsCommand([new(2, (ProficiencyLevel)3)]), 2027];
        // Deterministic first error: invalid IDs precede duplicates, duplicates precede level validation.
        yield return [new UpdateProfileSkillsCommand([new(0), new(0, (ProficiencyLevel)99)]), 2025];
        yield return [new UpdateProfileSkillsCommand([new(2), new(2, (ProficiencyLevel)99)]), 2026];
    }

    [Theory]
    [MemberData(nameof(InvalidCommands))]
    public async Task HandleAsync_ShouldValidateBeforeAccessingPersistence(UpdateProfileSkillsCommand command, int code)
    {
        var store = new FakeStore();
        var before = Snapshot(store);

        var exception = await Assert.ThrowsAsync<AppException>(() => Handler(store).HandleAsync(command));

        Assert.Equal(code, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Empty(store.Tokens);
        Assert.Empty(store.Removed);
        Assert.Equal(0, store.SaveCalls);
        Assert.Equal(before, Snapshot(store));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("owner", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(" ", true)]
    public async Task HandleAsync_ShouldRequireIdentityBeforeValidation(string? userId, bool authenticated)
    {
        var store = new FakeStore();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store, userId, authenticated).HandleAsync(new(null!)));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Empty(store.Tokens);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldRejectMissingOrAnotherUsersProfile()
    {
        var store = new FakeStore();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store, "another-user").HandleAsync(new([])));

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal("another-user", store.RequestedUserId);
        Assert.Single(store.Tokens);
        Assert.Empty(store.Removed);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldPropagateSaveFailure()
    {
        var store = new FakeStore { FailSave = true };
        await Assert.ThrowsAsync<InvalidOperationException>(() => Handler(store).HandleAsync(new([])));
        Assert.Equal(1, store.SaveCalls);
    }

    private static UpdateProfileSkillsHandler Handler(FakeStore store, string? userId = "owner", bool authenticated = true) =>
        new(new FakeCurrentUser(userId, authenticated), store, store, new());

    private static (long Id, ProficiencyLevel? Level)[] Snapshot(FakeStore store) =>
        store.Profile.JobSeekerSkills.Select(skill => (skill.SkillId, skill.ProficiencyLevel)).ToArray();

    private sealed record FakeCurrentUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakeStore : IJobSeekerSkillRepository, IUnitOfWork
    {
        public JobSeeker Profile { get; } = new() { Id = "owner", SelfIntroduction = "Keep introduction" };
        public List<Skill> Catalogue { get; } = [
            new() { Id = 1, Name = "Old skill" }, new() { Id = 2, Name = "Teamwork" },
            new() { Id = 3, Name = "Communication" }];
        public List<JobSeekerSkill> Removed { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public string? RequestedUserId { get; private set; }
        public IReadOnlyCollection<long> RequestedIds { get; private set; } = [];
        public int SaveCalls { get; private set; }
        public bool FailSave { get; init; }

        public FakeStore()
        {
            Profile.SetSkill(Catalogue[0], ProficiencyLevel.Beginner);
            Profile.SetSkill(Catalogue[1], ProficiencyLevel.Intermediate);
        }

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            RequestedUserId = jobSeekerId;
            Tokens.Add(cancellationToken);
            return Task.FromResult<JobSeeker?>(jobSeekerId == Profile.Id ? Profile : null);
        }

        public Task<IReadOnlyList<Skill>> GetAvailableSkillsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Skill>> GetByIdsAsync(
            IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default)
        {
            RequestedIds = skillIds;
            Tokens.Add(cancellationToken);
            return Task.FromResult<IReadOnlyList<Skill>>(Catalogue.Where(skill => skillIds.Contains(skill.Id)).ToList());
        }

        public void Remove(JobSeekerSkill skill) => Removed.Add(skill);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Tokens.Add(cancellationToken);
            SaveCalls++;
            return FailSave ? Task.FromException<int>(new InvalidOperationException("Save failed")) : Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
