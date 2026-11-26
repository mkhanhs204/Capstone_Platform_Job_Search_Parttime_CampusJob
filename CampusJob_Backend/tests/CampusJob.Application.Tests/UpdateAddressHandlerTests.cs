using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using CampusJob.Application.Features.Locations.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdateAddressHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobSeekerRepository _repo = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeLocationService _locationService = new();

    private UpdateAddressHandler CreateHandler() => new(
        _currentUser,
        _repo,
        _uow,
        new GeocodeAddressHandler(_locationService),
        new ReverseGeocodeHandler(_locationService));

    [Fact]
    public async Task HandleAsync_AutoReverseGeocodesAddress_WhenAddressIsBlankAndValidCoordinatesProvided()
    {
        var seeker = new JobSeeker { Id = "seeker-1" };
        _repo.Seeker = seeker;

        var result = await CreateHandler().HandleAsync(
            new UpdateAddressCommand("", Latitude: 10.77099, Longitude: 106.68111),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh", result.Value!.Address);
        Assert.Equal(10.77099, result.Value.Latitude);
        Assert.Equal(106.68111, result.Value.Longitude);
        Assert.Equal(seeker.Address, result.Value.Address);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task HandleAsync_AutoForwardGeocodesCoordinates_WhenCoordinatesOmitted()
    {
        var seeker = new JobSeeker { Id = "seeker-1" };
        _repo.Seeker = seeker;

        var result = await CreateHandler().HandleAsync(
            new UpdateAddressCommand("86 Cao Thắng, Quận 3, TP.HCM"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10.77099, result.Value!.Latitude);
        Assert.Equal(106.68111, result.Value.Longitude);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Theory]
    [InlineData(95.0, 106.68)]
    [InlineData(-95.0, 106.68)]
    [InlineData(10.77, 185.0)]
    [InlineData(10.77, -185.0)]
    public async Task HandleAsync_ReturnsFailure_WhenCoordinatesOutOfRange(double lat, double lng)
    {
        _repo.Seeker = new JobSeeker { Id = "seeker-1" };

        var result = await CreateHandler().HandleAsync(
            new UpdateAddressCommand("86 Cao Thắng, TP.HCM", Latitude: lat, Longitude: lng),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task HandleAsync_ReturnsFailure_WhenOnlyOneCoordinateProvided()
    {
        _repo.Seeker = new JobSeeker { Id = "seeker-1" };

        var result = await CreateHandler().HandleAsync(
            new UpdateAddressCommand("86 Cao Thắng, TP.HCM", Latitude: 10.77, Longitude: null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(0, _uow.SaveCount);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "seeker-1";
        public string? Email { get; set; } = "seeker@campusjob.test";
        public string? Role { get; set; } = "JOBSEEKER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeLocationService : ILocationService
    {
        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default)
            => Task.FromResult<(double, double)?>((10.77099, 106.68111));

        public Task<GeocodeResultDto?> ReverseGeocodeAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
            => Task.FromResult<GeocodeResultDto?>(new GeocodeResultDto(
                latitude,
                longitude,
                $"{latitude},{longitude}",
                "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh"));

        public Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default)
            => Task.FromResult(0.0);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) { SaveCount++; return Task.FromResult(1); }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public JobSeeker? Seeker { get; set; }
        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(Seeker);
        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(Seeker);
        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(Seeker != null);
        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerPreference?>(null);
        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>([]);
        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>([]);
        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TimeSlot>>([]);
        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>([]);
        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>([]);
        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult<JobSeekerSpecificBusyDate?>(null);
        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }
}
