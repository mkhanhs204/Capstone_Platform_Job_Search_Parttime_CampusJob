using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class UpdateProfileVisibilityHandlerTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Public, false)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Public, true)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Hidden, false)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Hidden, true)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Public, false)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Public, true)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Hidden, false)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Hidden, true)]
    public async Task HandleAsync_ShouldUpdateStateAndSaveOnlyWhenChanged(
        ProfileVisibility initial, ProfileVisibility requested, bool previouslyPublished)
    {
        var store = new FakeStore();
        var clock = new FakeClock();
        var previousTime = previouslyPublished ? clock.UtcNow.AddDays(-1) : (DateTime?)null;
        store.Profile.ProfileVisibility = initial;
        store.Profile.PublishedAtUtc = previousTime;
        using var cancellation = new CancellationTokenSource();

        var result = await Handler(store, clock).HandleAsync(new(requested), cancellation.Token);

        var changed = initial != requested;
        var expectedTime = changed && requested == ProfileVisibility.Public ? clock.UtcNow : previousTime;
        Assert.True(result.IsSuccess);
        Assert.Equal(new ProfileVisibilityDto(requested, expectedTime), result.Value);
        Assert.Equal(requested, store.Profile.ProfileVisibility);
        Assert.Equal(expectedTime, store.Profile.PublishedAtUtc);
        Assert.Equal(changed ? 1 : 0, store.SaveCalls);
        Assert.Equal("owner", store.RequestedId);
        Assert.Equal(changed ? 2 : 1, store.Tokens.Count);
        Assert.All(store.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Equal("Keep introduction", store.Profile.SelfIntroduction);
        Assert.Equal(10, Assert.Single(store.Profile.JobSeekerPortfolioMedia).Id);
        Assert.Equal(20, Assert.Single(store.Profile.JobSeekerSkills).SkillId);
        Assert.Equal("private-cv", store.Profile.JobSeekerCv!.FileUrl);
        Assert.Equal(1, Assert.Single(store.Profile.Applications).Id);
    }

    [Theory]
    [InlineData(null, 2029)]
    [InlineData(-1, 2030)]
    [InlineData(2, 2030)]
    public async Task HandleAsync_ShouldValidateVisibilityBeforeRepositoryAccess(int? value, int code)
    {
        var store = new FakeStore();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store, new()).HandleAsync(new((ProfileVisibility?)value)));

        Assert.Equal(code, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Empty(store.Tokens);
        Assert.Equal(0, store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, store.Profile.ProfileVisibility);
        Assert.Null(store.Profile.PublishedAtUtc);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("owner", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(" ", true)]
    public async Task HandleAsync_ShouldRequireIdentityBeforeValidation(string? id, bool authenticated)
    {
        var store = new FakeStore();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store, new(), id, authenticated).HandleAsync(new(null)));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Empty(store.Tokens);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldRejectMissingOrAnotherUsersProfile()
    {
        var store = new FakeStore();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(store, new(), "another-user").HandleAsync(new(ProfileVisibility.Public)));

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal("another-user", store.RequestedId);
        Assert.Single(store.Tokens);
        Assert.Equal(0, store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, store.Profile.ProfileVisibility);
    }

    [Fact]
    public async Task HandleAsync_ShouldPropagateSaveFailureInsteadOfReturningSuccess()
    {
        var store = new FakeStore { FailSave = true };
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(store, new()).HandleAsync(new(ProfileVisibility.Public)));
        Assert.Equal(1, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowPublishingWithoutCvSkillsOrExperience()
    {
        var store = new FakeStore();
        store.Profile.JobSeekerCv = null;
        store.Profile.JobSeekerSkills.Clear();
        store.Profile.JobSeekerPortfolioMedia.Clear();
        store.Profile.SelfIntroduction = null;
        var result = await Handler(store, new()).HandleAsync(new(ProfileVisibility.Public));

        Assert.True(result.IsSuccess);
        Assert.Equal(ProfileVisibility.Public, result.Value.ProfileVisibility);
        Assert.Equal(1, store.SaveCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldForwardCancelledRequestWithoutSaving()
    {
        var store = new FakeStore();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Handler(store, new()).HandleAsync(new(ProfileVisibility.Public), cancellation.Token));
        Assert.Equal(0, store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, store.Profile.ProfileVisibility);
    }

    private static UpdateProfileVisibilityHandler Handler(
        FakeStore store, FakeClock clock, string? id = "owner", bool authenticated = true) =>
        new(new FakeCurrentUser(id, authenticated), store, store, clock, new());

    private sealed record FakeCurrentUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakeClock : IClock
    {
        public DateTime UtcNow => new(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FakeStore : IJobSeekerRepository, IUnitOfWork
    {
        public JobSeeker Profile { get; } = new()
        {
            Id = "owner", SelfIntroduction = "Keep introduction",
            JobSeekerSkills = [new JobSeekerSkill { SkillId = 20 }],
            JobSeekerPortfolioMedia = [new JobSeekerPortfolioMedia { Id = 10 }],
            JobSeekerCv = new JobSeekerCv { FileUrl = "private-cv" },
            Applications = [new CampusJob.Domain.Entities.Application { Id = 1 }]
        };
        public string? RequestedId { get; private set; }
        public List<CancellationToken> Tokens { get; } = [];
        public int SaveCalls { get; private set; }
        public bool FailSave { get; init; }

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            RequestedId = jobSeekerId;
            Tokens.Add(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<JobSeeker?>(jobSeekerId == Profile.Id ? Profile : null);
        }

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Visibility updates must load a tracked profile.");

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(jobSeekerId == Profile.Id);

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerPreference?>(null);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeeekId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(Array.Empty<JobSeekerPreferredCategory>());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeSlot>>(Array.Empty<TimeSlot>());

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Array.Empty<JobSeekerSchedule>());

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Array.Empty<JobSeekerSpecificBusyDate>());

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeSlot { Id = 1, StartTime = startTime, EndTime = endTime });

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerSpecificBusyDate?>(null);

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }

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
