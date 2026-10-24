using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Tests;

public class GetMyProfileWorkspaceHandlerTests
{
    [Fact]
    public async Task HandleAsync_ShouldReturnMappedWorkspace_ForAuthenticatedJobSeeker()
    {
        var jobSeeker = CreateJobSeeker();
        jobSeeker.JobSeekerSkills.Add(new JobSeekerSkill
        {
            JobSeekerId = jobSeeker.Id,
            SkillId = 2,
            ProficiencyLevel = ProficiencyLevel.Advanced,
            Skill = new Skill { Id = 2, Name = "Teamwork" }
        });
        jobSeeker.JobSeekerSkills.Add(new JobSeekerSkill
        {
            JobSeekerId = jobSeeker.Id,
            SkillId = 1,
            ProficiencyLevel = ProficiencyLevel.Intermediate,
            Skill = new Skill { Id = 1, Name = "Communication" }
        });
        jobSeeker.JobSeekerPortfolioMedia.Add(new JobSeekerPortfolioMedia
        {
            Id = 20,
            JobSeekerId = jobSeeker.Id,
            MediaType = PortfolioMediaType.Video,
            MediaUrl = "stored-video-url",
            Caption = "Video",
            DisplayOrder = 2
        });
        jobSeeker.JobSeekerPortfolioMedia.Add(new JobSeekerPortfolioMedia
        {
            Id = 10,
            JobSeekerId = jobSeeker.Id,
            MediaType = PortfolioMediaType.Image,
            MediaUrl = "stored-image-url",
            Caption = "Image",
            DisplayOrder = 1
        });
        jobSeeker.JobSeekerCv = new JobSeekerCv
        {
            Id = 5,
            JobSeekerId = jobSeeker.Id,
            FileUrl = "stored-cv-url",
            OriginalFileName = "cv.pdf",
            UploadedAtUtc = new DateTime(2026, 10, 18, 8, 30, 0, DateTimeKind.Utc)
        };

        var repository = new FakeJobSeekerRepository(jobSeeker);
        var handler = new GetMyProfileWorkspaceHandler(
            new FakeCurrentUser(jobSeeker.Id, true),
            repository);

        var result = await handler.HandleAsync(new GetMyProfileWorkspaceQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(jobSeeker.Id, repository.RequestedJobSeekerId);
        Assert.Equal("Student Name", result.Value.DisplayName);
        Assert.Equal(21.0123, result.Value.Location.Latitude, 4);
        Assert.Equal(105.8123, result.Value.Location.Longitude, 4);
        Assert.Equal(["Communication", "Teamwork"], result.Value.Skills.Select(skill => skill.Name));
        Assert.Equal([10L, 20L], result.Value.PortfolioMedia.Select(media => media.Id));
        Assert.Equal("cv.pdf", result.Value.CurrentCv?.OriginalFileName);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnEmptySections_WhenOptionalProfileDataDoesNotExist()
    {
        var jobSeeker = CreateJobSeeker();
        var handler = new GetMyProfileWorkspaceHandler(
            new FakeCurrentUser(jobSeeker.Id, true),
            new FakeJobSeekerRepository(jobSeeker));

        var result = await handler.HandleAsync(new GetMyProfileWorkspaceQuery());

        Assert.Empty(result.Value.Skills);
        Assert.Empty(result.Value.PortfolioMedia);
        Assert.Null(result.Value.CurrentCv);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("jobseeker-1", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task HandleAsync_ShouldRequireAuthenticatedIdentity_BeforeRepositoryAccess(
        string? userId, bool isAuthenticated)
    {
        var repository = new FakeJobSeekerRepository(CreateJobSeeker());
        var handler = new GetMyProfileWorkspaceHandler(
            new FakeCurrentUser(userId, isAuthenticated),
            repository);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyProfileWorkspaceQuery()));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(1001, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.Unauthenticated, exception.ErrorCode.Type);
        Assert.Null(repository.RequestedJobSeekerId);
    }

    [Fact]
    public async Task HandleAsync_ShouldUseSharedNotFoundCode_WhenProfileDoesNotExist()
    {
        const string userId = "jobseeker-missing";
        var repository = new FakeJobSeekerRepository(null);
        var handler = new GetMyProfileWorkspaceHandler(
            new FakeCurrentUser(userId, true),
            repository);

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyProfileWorkspaceQuery()));

        Assert.Same(ErrorCode.JobSeekerNotFound, exception.ErrorCode);
        Assert.Equal(2001, exception.ErrorCode.Code);
        Assert.Equal(ErrorType.NotFound, exception.ErrorCode.Type);
        Assert.Equal("Job Seeker profile was not found.", exception.Message);
        Assert.Equal(userId, repository.RequestedJobSeekerId);
    }

    private static JobSeeker CreateJobSeeker()
    {
        const string jobSeekerId = "jobseeker-1";
        return new JobSeeker
        {
            Id = jobSeekerId,
            Address = "Hanoi",
            Location = new Point(105.8123, 21.0123) { SRID = 4326 },
            SelfIntroduction = "Ready for part-time work.",
            ProfileVisibility = ProfileVisibility.Public,
            PublishedAtUtc = new DateTime(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc),
            User = new User
            {
                Id = jobSeekerId,
                Username = "student",
                Email = "student@example.com",
                PasswordHash = "not-returned",
                FullName = "Student Name",
                AvatarUrl = "avatar-url"
            }
        };
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        private readonly JobSeeker? _jobSeeker;

        public FakeJobSeekerRepository(JobSeeker? jobSeeker)
        {
            _jobSeeker = jobSeeker;
        }

        public string? RequestedJobSeekerId { get; private set; }

        public Task<JobSeeker?> GetProfileWorkspaceAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            RequestedJobSeekerId = jobSeekerId;
            return Task.FromResult(_jobSeeker);
        }

        public Task<JobSeeker?> GetForUpdateAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_jobSeeker);
        }

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_jobSeeker != null);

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
