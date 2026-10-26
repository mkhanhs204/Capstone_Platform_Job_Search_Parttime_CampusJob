using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class GetMyPublicProfilePreviewHandlerTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task HandleAsync_ShouldMapOrderedPreview_WithoutChangingProfile(ProfileVisibility visibility)
    {
        var publishedAt = new DateTime(2026, 10, 24, 8, 0, 0, DateTimeKind.Utc);
        var owner = new JobSeeker
        {
            Id = "owner", SelfIntroduction = "Ready for work", ProfileVisibility = visibility,
            PublishedAtUtc = publishedAt,
            User = new User { Id = "owner", FullName = "Student", AvatarUrl = "avatar-url" }
        };
        owner.JobSeekerSkills.Add(new JobSeekerSkill { SkillId = 2, Skill = new Skill { Id = 2, Name = "Teamwork" }, ProficiencyLevel = ProficiencyLevel.Advanced });
        owner.JobSeekerSkills.Add(new JobSeekerSkill { SkillId = 3, Skill = new Skill { Id = 3, Name = "Communication" } });
        owner.JobSeekerSkills.Add(new JobSeekerSkill { SkillId = 1, Skill = new Skill { Id = 1, Name = "Communication" }, ProficiencyLevel = ProficiencyLevel.Beginner });
        owner.JobSeekerPortfolioMedia.Add(new JobSeekerPortfolioMedia { Id = 30, MediaType = PortfolioMediaType.Link, MediaUrl = "https://example.com", Caption = "Link", DisplayOrder = 2 });
        owner.JobSeekerPortfolioMedia.Add(new JobSeekerPortfolioMedia { Id = 20, MediaType = PortfolioMediaType.Video, MediaUrl = "video-url", Caption = "Video", DisplayOrder = 1 });
        owner.JobSeekerPortfolioMedia.Add(new JobSeekerPortfolioMedia { Id = 10, MediaType = PortfolioMediaType.Image, MediaUrl = "image-url", Caption = null, DisplayOrder = 1 });
        var repository = new FakeRepository(owner);
        using var cancellation = new CancellationTokenSource();

        var result = await Handler(repository).HandleAsync(new(), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("Student", result.Value.DisplayName);
        Assert.Equal("avatar-url", result.Value.AvatarUrl);
        Assert.Equal("Ready for work", result.Value.SelfIntroduction);
        Assert.Equal(new[] {
            new ProfileSkillDto(1, "Communication", ProficiencyLevel.Beginner),
            new ProfileSkillDto(3, "Communication", null),
            new ProfileSkillDto(2, "Teamwork", ProficiencyLevel.Advanced)
        }, result.Value.Skills);
        Assert.Equal(new[] {
            new PortfolioMediaDto(10, PortfolioMediaType.Image, "image-url", null, 1),
            new PortfolioMediaDto(20, PortfolioMediaType.Video, "video-url", "Video", 1),
            new PortfolioMediaDto(30, PortfolioMediaType.Link, "https://example.com", "Link", 2)
        }, result.Value.PortfolioMedia);
        Assert.Equal("owner", repository.RequestedId);
        Assert.Equal(1, repository.ReadCalls);
        Assert.Equal(cancellation.Token, repository.CancellationToken);
        Assert.Equal(visibility, owner.ProfileVisibility);
        Assert.Equal(publishedAt, owner.PublishedAtUtc);
        Assert.Equal(new long[] { 2, 3, 1 }, owner.JobSeekerSkills.Select(skill => skill.SkillId));
        Assert.Equal(new long[] { 30, 20, 10 }, owner.JobSeekerPortfolioMedia.Select(media => media.Id));
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowIncompleteHiddenProfileWithEmptySections()
    {
        // Location and CV are deliberately absent: neither is required by the preview contract.
        var owner = new JobSeeker { Id = "owner", User = new User() };
        var result = await Handler(new FakeRepository(owner)).HandleAsync(new());

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.DisplayName);
        Assert.Null(result.Value.AvatarUrl);
        Assert.Null(result.Value.SelfIntroduction);
        Assert.Empty(result.Value.Skills);
        Assert.Empty(result.Value.PortfolioMedia);
        Assert.Equal(ProfileVisibility.Hidden, owner.ProfileVisibility);
        Assert.Null(owner.PublishedAtUtc);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("owner", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task HandleAsync_ShouldRejectInvalidIdentityBeforeReading(string? userId, bool authenticated)
    {
        var repository = new FakeRepository(null);
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            Handler(repository, userId, authenticated).HandleAsync(new()));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, repository.ReadCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldUseSharedNotFoundCode_WhenCurrentProfileDoesNotExist()
    {
        var repository = new FakeRepository(null);
        var exception = await Assert.ThrowsAsync<AppException>(() => Handler(repository).HandleAsync(new()));

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal("owner", repository.RequestedId);
        Assert.Equal(1, repository.ReadCalls);
    }

    [Fact]
    public async Task HandleAsync_ShouldPropagateCancellationToReadRepository()
    {
        var repository = new FakeRepository(null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Handler(repository).HandleAsync(new(), cancellation.Token));
        Assert.Equal(cancellation.Token, repository.CancellationToken);
    }

    private static GetMyPublicProfilePreviewHandler Handler(
        FakeRepository repository, string? userId = "owner", bool authenticated = true) =>
        new(new FakeCurrentUser(userId, authenticated), repository);

    private sealed record FakeCurrentUser(string? UserId, bool IsAuthenticated) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => null;
    }

    private sealed class FakeRepository(JobSeeker? profile) : IJobSeekerRepository
    {
        public string? RequestedId { get; private set; }
        public int ReadCalls { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            RequestedId = jobSeekerId;
            CancellationToken = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(profile);
        }

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Preview must use the read-only repository method.");

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(profile != null);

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
    }
}
