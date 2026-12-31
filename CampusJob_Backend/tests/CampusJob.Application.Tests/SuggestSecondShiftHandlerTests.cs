using System.Reflection;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public sealed partial class SuggestSecondShiftHandlerTests
{
    private static readonly GeometryFactory GeoFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
    // Ngày đang xem là Thứ Ba 29/12/2026; "bây giờ" là 08:00 Thứ Hai 28/12 giờ Việt Nam.
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly DateTime NowUtc = new(2026, 12, 28, 1, 0, 0, DateTimeKind.Utc);
    private static readonly JourneyOriginInputDto Home = new(21.04, 105.79, "Trọ");

    [Fact]
    public async Task SpecExampleGivesTwentyMinutesSlackAndHomeAt2120()
    {
        var h = new Harness(First(), Second(2, 18, 21));
        var response = await h.RunAsync(home: Home);

        Assert.Equal("OK", response.Status);
        var item = Assert.Single(response.Suggestions);
        Assert.Equal(20, item.SlackMin);
        Assert.Equal(25, item.TravelMin);
        Assert.Equal("2026-12-29T21:20", item.HomeArrivalLocal);
        Assert.Equal(180, item.AddedWorkMinutes);
        Assert.Equal(105_000m, item.AddedPay);
        // Đi 25 + về từ ca 2 (20) − về thẳng từ ca 1 (15).
        Assert.Equal(30, item.AddedTravelMin);
        // Về 21:20 thay vì 17:15.
        Assert.Equal(245, item.LaterHomeMin);
        Assert.True(h.Routes.OutboundOrigins.Count == 1 && h.Routes.ReturnDestination!.IsPrivate);
    }

    [Theory]
    [InlineData(21, 20, "OK")]
    [InlineData(21, 19, "EMPTY")]
    public async Task HomeByIsExact(int hour, int minute, string status)
    {
        var response = await new Harness(First(), Second(2, 18, 21)).RunAsync(home: Home, homeBy: new(hour, minute, 0));
        Assert.Equal(status, response.Status);
    }

    [Fact]
    public async Task KeepsTheFiveWithTheLeastTravelThenTheEarliestStart()
    {
        var jobs = Enumerable.Range(2, 6).Select(id => Second(id, 18, 21, lng: 105.78 + id * 0.001)).ToArray();
        var h = new Harness([First(), .. jobs]);
        h.Routes.MinutesByLongitude = lng => (int)Math.Round((lng - 105.78) * 1000) is var n && n == 7 ? 1 : 20;

        var response = await h.RunAsync();

        Assert.Equal(new long[] { 7, 2, 3, 4, 5 }, response.Suggestions.Select(x => x.JobId));
    }

    [Theory]
    [InlineData(0, ApplicationStatus.Confirmed, "DAY_FULL")]
    [InlineData(1, ApplicationStatus.Confirmed, "OK")]
    [InlineData(0, ApplicationStatus.Pending, "OK")]
    public async Task TheDailyLimitCountsOnlyConfirmedShiftsOfThatDay(int dayOffset, ApplicationStatus status, string expected)
    {
        var h = new Harness(First(), Second(2, 18, 21));
        h.Applications.Add(Applied(90, 900, status, Today.AddDays(dayOffset), 8, 11));

        var response = await h.RunAsync();

        Assert.Equal(expected, response.Status);
        Assert.True(response.ScheduleChecked);
        if (expected == "DAY_FULL") Assert.Equal(0, h.Routes.Calls);
    }

    [Fact]
    public async Task AnAlreadyAppliedShiftIsLeftOutWhateverItsStatus()
    {
        var h = new Harness(First(), Second(2, 18, 21), Second(3, 18, 21));
        h.Applications.Add(Applied(2, 2002, ApplicationStatus.Rejected, Today, 18, 21));

        var response = await h.RunAsync();

        Assert.Equal(new long[] { 3 }, response.Suggestions.Select(x => x.JobId));
    }

    [Fact]
    public async Task AFilledFirstShiftStillGetsSuggestionsOnlyWhenTheSeekerApplied()
    {
        var full = First(vacancies: 0);
        var h = new Harness(full, Second(2, 18, 21));
        Assert.Equal("NOT_SUPPORTED", (await h.RunAsync()).Status);

        h.Applications.Add(Applied(1, 1001, ApplicationStatus.Pending, Today, 13, 17));
        Assert.Equal("OK", (await h.RunAsync()).Status);
    }

    [Fact]
    public async Task ABusySlotBetweenTheShiftsAsksWhereTheSeekerIs()
    {
        var h = new Harness(First(), Second(2, 18, 21));
        h.Busy.Add(new JobSeekerSpecificBusyDate
        {
            BusyDate = Today,
            TimeSlot = new TimeSlot { StartTime = new(17, 30, 0), EndTime = new(17, 50, 0) }
        });

        var response = await h.RunAsync();

        Assert.Equal(("OK", 1), (response.Status, response.WaitingForAnswer));
        Assert.Empty(response.Suggestions);
        Assert.Equal(new MidStopQuestionDto(2, "Thứ Ba", "17:30", "17:50"), Assert.Single(response.MidStopQuestions));
    }

    [Theory]
    [InlineData(false, "JOBSEEKER")]
    [InlineData(true, "RECRUITER")]
    public async Task GuestsAndOtherRolesGetNoScheduleCheck(bool signedIn, string role)
    {
        var h = new Harness(First(), Second(2, 18, 21)) { SignedIn = signedIn, Role = role };

        var response = await h.RunAsync();

        Assert.False(response.ScheduleChecked);
        Assert.Equal("OK", response.Status);
        Assert.DoesNotContain("GetSeekerApplicationsAsync", h.Calls);
        Assert.DoesNotContain("GetWeeklySchedulesWithSlotsAsync", h.Calls);
    }

    [Fact]
    public async Task AnOvernightFirstShiftHasNoSuggestion()
    {
        var response = await new Harness(First(start: 22, end: 2), Second(2, 23, 3)).RunAsync();
        Assert.Equal("EMPTY", response.Status);
    }

    [Fact]
    public async Task MonthlyPayIsShownAsALabelOnlyAndProjectsNeverAppear()
    {
        var monthly = Second(2, 18, 21);
        monthly.SalaryType = SalaryType.Monthly;
        monthly.Salary = 3_000_000m;
        var project = Second(3, 18, 21);
        project.JobType = JobType.ProjectDeadline;

        var response = await new Harness(First(), monthly, project).RunAsync();

        var item = Assert.Single(response.Suggestions);
        Assert.Equal(2, item.JobId);
        Assert.Null(item.AddedPay);
        Assert.False(string.IsNullOrWhiteSpace(item.SalaryLabel));
    }

    [Fact]
    public async Task WithAHomeOnlyTheNineteenNearestPlacesAreEstimated()
    {
        var jobs = Enumerable.Range(2, 30).Select(id => Second(id, 18, 21, lng: 105.78 + id * 0.0005)).ToArray();
        var h = new Harness([First(), .. jobs]);

        var response = await h.RunAsync(home: Home);

        Assert.Equal(20, h.Routes.OutboundOrigins[0]); // 19 địa điểm + nhà
        Assert.Equal(19, h.Routes.ReturnSources);
        Assert.All(response.Suggestions, x => Assert.InRange(x.JobId, 2, 20));
    }

    [Fact]
    public async Task EveryLegFailingIsRouteUnavailableButNoRouteIsSimplyEmpty()
    {
        var h = new Harness(First(), Second(2, 18, 21));
        h.Routes.Fail = RouteLegStatus.RouteUnavailable;
        Assert.Equal("ROUTE_UNAVAILABLE", (await h.RunAsync()).Status);
        h.Routes.Fail = RouteLegStatus.NoRoute;
        Assert.Equal("EMPTY", (await h.RunAsync()).Status);
    }

    [Fact]
    public async Task RejectsBadRestAndHomeByWithoutHome()
    {
        var h = new Harness(First());
        var error = await Assert.ThrowsAsync<ValidationException>(() => h.RunAsync(rest: 10, homeBy: new(22, 0, 0)));
        Assert.Contains("RestMinutes", error.Errors.Keys);
        Assert.Contains("HomeBy", error.Errors.Keys);
    }

    [Fact]
    public void TheForecastProviderIsNotADependency() =>
        Assert.DoesNotContain(typeof(SuggestSecondShiftHandler).GetConstructors().Single().GetParameters(),
            parameter => parameter.ParameterType == typeof(ITrafficRouteProvider));

    private static Job BaseJob(long id, double lng, int start, int end, int vacancies)
    {
        var job = new Job
        {
            Id = id,
            Title = $"Việc {id}",
            Address = "Cầu Giấy, Hà Nội",
            Location = GeoFactory.CreatePoint(new Coordinate(lng, 21.03)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            JobType = JobType.SpecificShift,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = NowUtc.AddDays(10),
            Salary = 35_000m,
            SalaryType = SalaryType.Hourly,
            Recruiter = new Recruiter { Id = "rec", CompanyName = "Campus Partner" }
        };
        job.JobTimeSlots =
        [
            new JobTimeSlot
            {
                Id = id * 1000 + 1 + (id == 1 ? 0 : 1), JobId = id, Job = job, WorkDate = Today,
                StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end), Vacancies = vacancies, Applications = []
            }
        ];
        return job;
    }

    // Ca 1: việc 1, slot 1001. Ca 2 của việc N: slot N*1000+2.
    private static Job First(int start = 13, int end = 17, int vacancies = 2) => BaseJob(1, 105.78, start, end, vacancies);

    private static Job Second(long id, int start, int end, double lng = 105.79) => BaseJob(id, lng, start, end, 2);

    private static JobApplication Applied(long jobId, long slotId, ApplicationStatus status, DateOnly date, int start, int end)
    {
        var row = new JobApplication
        {
            JobId = jobId, JobSeekerId = "seeker", JobTimeSlotId = slotId,
            Job = new Job { Id = jobId, JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot { Id = slotId, WorkDate = date, StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end) }
        };
        typeof(JobApplication).GetProperty(nameof(JobApplication.Status))!.SetValue(row, status);
        return row;
    }

    private sealed class Harness(params Job[] jobs)
    {
        public bool SignedIn { get; init; } = true;
        public string Role { get; init; } = "JOBSEEKER";
        public List<JobApplication> Applications { get; } = [];
        public List<JobSeekerSpecificBusyDate> Busy { get; } = [];
        public List<JobSeekerSchedule> Weekly { get; } = [];
        public List<string> Calls { get; } = [];
        public JobSeekerPreference? Preference { get; set; }
        public List<JobSeekerPreferredCategory> Categories { get; } = [];
        public FakeRoutes Routes { get; } = new();

        public async Task<SuggestSecondShiftResponse> RunAsync(
            JourneyOriginInputDto? home = null, TimeSpan? homeBy = null, int rest = 15,
            JourneyOriginInputDto? school = null, IReadOnlyList<MidStopInputDto>? midStops = null,
            string firstRef = "slot:1001")
        {
            var handler = new SuggestSecondShiftHandler(
                new Discovery(jobs),
                Routes,
                Fake<IApplicationRepository>.Of(Calls, ("GetSeekerApplicationsAsync",
                    () => Task.FromResult<IReadOnlyList<JobApplication>>(Applications))),
                Fake<IJobSeekerRepository>.Of(Calls,
                    ("GetWeeklySchedulesWithSlotsAsync", () => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Weekly)),
                    ("GetUpComingSpecificBusyDateAsync", () => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Busy)),
                    ("GetPreferencesAsync", () => Task.FromResult(Preference)),
                    ("GetPreferredCategoriesWithDetailAsync", () => Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(Categories))),
                Fake<IUserRepository>.Of(Calls, ("GetByIdWithRoleAsync", () => Task.FromResult<User?>(new User
                {
                    Id = "seeker", AccountStatus = AccountStatus.Active, Role = new Role { Name = Role }
                }))),
                new CurrentUser(SignedIn),
                new Clock());
            var result = await handler.HandleAsync(new SuggestSecondShiftRequest(
                new FirstShiftInputDto(1, firstRef, Today), "moto", rest, home, homeBy, school, midStops));
            return result.Value;
        }
    }

    // Đi từ ca 1 mất 25 phút, về thẳng từ ca 1 mất 15 phút, về từ ca 2 mất 20 phút.
    private sealed class FakeRoutes : IRouteEstimateProvider
    {
        public Func<double, int>? MinutesByLongitude { get; set; }
        public Func<RoutePoint, RoutePoint, int>? MinutesBetween { get; set; }
        public RouteLegStatus? Fail { get; set; }
        public List<int> OutboundOrigins { get; } = [];
        public int ReturnSources { get; private set; }
        public RoutePoint? ReturnDestination { get; private set; }
        public int Calls { get; private set; }

        public Task<IReadOnlyList<RouteLegEstimate>> EstimateOneToManyAsync(RoutePoint origin, IReadOnlyList<RoutePoint> destinations,
            RouteTravelMode mode, DateTimeOffset departAt, CancellationToken cancellationToken = default)
        {
            Calls++;
            OutboundOrigins.Add(destinations.Count);
            return Task.FromResult<IReadOnlyList<RouteLegEstimate>>(destinations
                .Select(point => Leg(MinutesBetween?.Invoke(origin, point) ??
                    (point.IsPrivate ? 15 : MinutesByLongitude?.Invoke(point.Longitude) ?? 25))).ToArray());
        }

        public Task<IReadOnlyList<RouteLegEstimate>> EstimateManyToOneAsync(IReadOnlyList<RoutePoint> origins, RoutePoint destination,
            RouteTravelMode mode, DateTimeOffset departAt, CancellationToken cancellationToken = default)
        {
            Calls++;
            ReturnSources = origins.Count;
            ReturnDestination = destination;
            return Task.FromResult<IReadOnlyList<RouteLegEstimate>>(
                origins.Select(origin => Leg(MinutesBetween?.Invoke(origin, destination) ?? 20)).ToArray());
        }

        private RouteLegEstimate Leg(int minutes) => Fail switch
        {
            RouteLegStatus.NoRoute => RouteLegEstimate.NoRoute("fake", NowUtc),
            RouteLegStatus.RouteUnavailable => RouteLegEstimate.Unavailable("fake", NowUtc),
            _ => RouteLegEstimate.BaselineOk(minutes, 4000, "fake", NowUtc)
        };
    }

    private sealed class Discovery(IReadOnlyList<Job> jobs) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(new JobDiscoveryQueryCandidates(jobs, []));

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(IReadOnlyList<long> jobIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(jobs.Where(x => jobIds.Contains(x.Id)).ToArray());

        public Task<Job?> GetJobForApplicantJourneyAsync(long jobId, CancellationToken cancellationToken = default) =>
            Task.FromResult(jobs.FirstOrDefault(x => x.Id == jobId));
    }

    private sealed class CurrentUser(bool signedIn) : ICurrentUser
    {
        public string? UserId => signedIn ? "seeker" : null;
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => signedIn;
    }

    private sealed class Clock : IClock
    {
        public DateTime UtcNow => NowUtc;
    }

    /// <summary>Chỉ trả lời những hàm được khai báo; hàm khác ném lỗi để lộ lời gọi ngoài dự kiến.</summary>
    public class Fake<T> : DispatchProxy where T : class
    {
        private List<string> _calls = [];
        private Dictionary<string, Func<object>> _answers = [];

        public static T Of(List<string> calls, params (string Name, Func<object> Answer)[] answers)
        {
            var proxy = Create<T, Fake<T>>();
            var fake = (Fake<T>)(object)proxy;
            fake._calls = calls;
            fake._answers = answers.ToDictionary(x => x.Name, x => x.Answer);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            _calls.Add(method!.Name);
            return _answers.TryGetValue(method.Name, out var answer)
                ? answer()
                : throw new NotSupportedException(method.Name);
        }
    }
}
