using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.PlanJourneyRoute;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using NetTopologySuite;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public sealed class PlanJourneyRouteHandlerTests
{
    private static readonly GeometryFactory GeoFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    // Thứ Ba 29/12/2026, 08:00 giờ Việt Nam.
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly DateTime NowUtc = new(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc);
    private static readonly JourneyOriginInputDto Origin = new(21.0368, 105.7825, "Trường");
    private const string Polyline = "_p~iF~ps|U_ulLnnqC";

    [Theory]
    [InlineData(50, JourneyVerdictCodes.OnTimeWithBuffer, null)]
    [InlineData(51, JourneyVerdictCodes.ShortBuffer, null)]
    [InlineData(60, JourneyVerdictCodes.ShortBuffer, null)]
    [InlineData(61, JourneyVerdictCodes.Late, 1)]
    public async Task VerdictBoundaries(int minutes, string verdict, int? late)
    {
        var response = await RunAsync(SpecificJob(), Provider(minutes));

        var route = Assert.Single(Assert.Single(response.Legs).Routes);
        Assert.Equal(verdict, route.Verdict);
        Assert.Equal(late, route.LateMinutes);
        Assert.Equal(new DateTime(2026, 12, 29, 17, 0, 0).AddMinutes(minutes).ToString("yyyy-MM-dd'T'HH:mm"), route.ArriveLocal);
    }

    [Fact]
    public async Task ThreeRoutesGetOwnVerdictAndId()
    {
        var response = await RunAsync(SpecificJob(), Provider(50, 60, 61));

        var routes = response.Legs[0].Routes;
        Assert.Equal(["r0", "r1", "r2"], routes.Select(x => x.RouteId));
        Assert.Equal(
            [JourneyVerdictCodes.OnTimeWithBuffer, JourneyVerdictCodes.ShortBuffer, JourneyVerdictCodes.Late],
            routes.Select(x => x.Verdict));
    }

    [Fact]
    public async Task ForecastLatestDepartureComesFromArriveByCallAndDropsSeconds()
    {
        var provider = new FakeProvider(request => request.ArriveAt.HasValue
            ? Ok(RouteEstimateBasis.Forecast, Route(36, new DateTimeOffset(2026, 12, 29, 17, 14, 58, Vietnam)))
            : Ok(RouteEstimateBasis.Forecast, Route(36)));

        var response = await RunAsync(SpecificJob(), provider);

        Assert.Equal("2026-12-29T17:14", response.LatestDepartLocal);
        Assert.False(response.LatestDepartPassed);
        var arriveBy = Assert.Single(provider.Requests, x => x.ArriveAt.HasValue);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 17, 50, 0, Vietnam), arriveBy.ArriveAt);
        Assert.Equal(1, arriveBy.MaxRoutes);
        Assert.False(arriveBy.IncludeSteps);
        var depart = Assert.Single(provider.Requests, x => x.DepartAt.HasValue);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 17, 0, 0, Vietnam), depart.DepartAt);
        Assert.True(depart.Origin.IsPrivate);
    }

    [Fact]
    public async Task FailedArriveByCallKeepsRoutesWithoutLatestDeparture()
    {
        var provider = new FakeProvider(request => request.ArriveAt.HasValue
            ? TrafficRouteResult.Unavailable(TrafficFallbackReason.ProviderError, "TomTom")
            : Ok(RouteEstimateBasis.Forecast, Route(36)));

        var response = await RunAsync(SpecificJob(), provider);

        Assert.Single(response.Legs[0].Routes);
        Assert.Null(response.LatestDepartLocal);
    }

    [Fact]
    public async Task BaselineLatestDepartureSubtractsDurationAndReportsFallback()
    {
        var provider = new FakeProvider(request => request.ArriveAt.HasValue
            ? TrafficRouteResult.Unavailable(TrafficFallbackReason.DailyLimitReached, "TomTom")
            : Ok(RouteEstimateBasis.Baseline, Route(36)) with { FallbackReason = TrafficFallbackReason.DailyLimitReached });

        var response = await RunAsync(SpecificJob(), provider);

        Assert.Equal("2026-12-29T17:14", response.LatestDepartLocal);
        Assert.Equal("Baseline", response.Legs[0].Basis);
        Assert.Equal("DAILY_LIMIT", response.Legs[0].FallbackReason);
    }

    [Theory]
    [InlineData(TrafficRouteStatus.NoRoute, JourneyVerdictCodes.NoRoute)]
    [InlineData(TrafficRouteStatus.Unavailable, JourneyVerdictCodes.RouteUnavailable)]
    public async Task FailedLegHasNoVerdict(TrafficRouteStatus status, string legStatus)
    {
        var provider = new FakeProvider(_ =>
            new TrafficRouteResult(status, RouteEstimateBasis.Unknown, [], TrafficFallbackReason.None, "TomTom"));

        var response = await RunAsync(SpecificJob(), provider);

        Assert.Equal("OK", response.Status);
        Assert.Equal(legStatus, response.Legs[0].Status);
        Assert.Empty(response.Legs[0].Routes);
        Assert.Null(response.LatestDepartLocal);
    }

    [Fact]
    public async Task OvernightShiftEndsNextDay()
    {
        var job = SpecificJob(start: new TimeSpan(22, 0, 0), end: new TimeSpan(2, 0, 0));

        var response = await RunAsync(job, Provider(30), Request(departTime: new TimeSpan(21, 0, 0)));

        Assert.True(response.Shift!.IsOvernight);
        Assert.Equal("2026-12-29T22:00", response.Shift.StartLocal);
        Assert.Equal("2026-12-30T02:00", response.Shift.EndLocal);
    }

    [Fact]
    public async Task RecurringShiftRunsOnCommittedWeekday()
    {
        var response = await RunAsync(RecurringJob("[2,4]"), Provider(30), Request(shiftRef: "recurring:7"));

        Assert.Equal("OK", response.Status);
        Assert.Single(response.Legs[0].Routes);
        Assert.NotNull(response.Shift!.RecurringScope);
    }

    [Fact]
    public async Task RecurringShiftOnOtherWeekdayIsUnavailable()
    {
        var provider = Provider(30);

        var response = await RunAsync(RecurringJob("[3,5]"), provider, Request(shiftRef: "recurring:7"));

        Assert.Equal("UNAVAILABLE", response.Status);
        Assert.Equal("Ca này không diễn ra vào ngày đã chọn.", response.StatusText);
        Assert.Empty(provider.Requests);
    }

    public static TheoryData<string, string> UnavailableCases => new()
    {
        { "remote", "Việc làm từ xa nên không cần tính đường đi." },
        { "project", "Việc theo dự án không có giờ làm cố định nên chưa tính được giờ đi." },
        { "fallback-location", "Tin này chưa có vị trí làm việc chính xác." },
        { "unknown-shift", "Không tìm thấy ca làm việc." },
        { "wrong-shift-type", "Không tìm thấy ca làm việc." },
        { "full", "Ca này đã hết chỗ hoặc không còn nhận đơn." },
        { "other-date", "Ca này không diễn ra vào ngày đã chọn." },
        { "hidden", "Không tìm thấy tin tuyển dụng." }
    };

    [Theory]
    [MemberData(nameof(UnavailableCases))]
    public async Task UnavailableCasesNeverCallTheMapService(string scenario, string message)
    {
        var job = SpecificJob(vacancies: scenario == "full" ? 0 : 2);
        var request = Request();
        switch (scenario)
        {
            case "remote": job.IsRemote = true; break;
            case "project": job.JobType = JobType.ProjectDeadline; break;
            case "fallback-location": job.LocationSource = JobLocationSource.FallbackCoordinate; break;
            case "unknown-shift": request = Request(shiftRef: "slot:999"); break;
            case "wrong-shift-type": request = Request(shiftRef: "recurring:501"); break;
            case "other-date": request = Request(workDate: Today.AddDays(1)); break;
            case "hidden": job.IsHidden = true; break;
        }

        var provider = Provider(30);
        var response = await RunAsync(job, provider, request);

        Assert.Equal("UNAVAILABLE", response.Status);
        Assert.Equal(message, response.StatusText);
        Assert.Empty(response.Legs);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task HiddenAndMissingJobsLookIdentical()
    {
        var hidden = SpecificJob();
        hidden.IsHidden = true;

        var fromHidden = await RunAsync(hidden, Provider(30));
        var fromMissing = await RunAsync(null, Provider(30));

        Assert.Equal(fromMissing with { Legs = fromHidden.Legs }, fromHidden);
        Assert.Equal(string.Empty, fromHidden.Title);
        Assert.Equal(string.Empty, fromHidden.Address);
    }

    [Fact]
    public async Task DepartureJustPassedUsesCurrentMinuteRoundedUp()
    {
        var provider = Provider(30);

        var response = await RunAsync(SpecificJob(), provider,
            Request(departTime: new TimeSpan(7, 58, 0)), NowUtc.AddSeconds(30));

        Assert.Equal("2026-12-29T08:01", response.Legs[0].DepartLocal);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 8, 1, 0, Vietnam),
            Assert.Single(provider.Requests, x => x.DepartAt.HasValue).DepartAt);
    }

    [Fact]
    public async Task DepartureLongPassedIsRejected()
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => RunAsync(SpecificJob(), Provider(30), Request(departTime: new TimeSpan(7, 54, 0))));

        Assert.Contains("DepartTime", error.Errors.Keys);
    }

    [Theory]
    [InlineData("shift")]
    [InlineData("slot:0")]
    [InlineData("")]
    public async Task InvalidShiftRefIsRejected(string shiftRef)
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => RunAsync(SpecificJob(), Provider(30), Request(shiftRef: shiftRef)));

        Assert.Contains("ShiftRef", error.Errors.Keys);
    }

    [Fact]
    public async Task PassedArrivalTargetSkipsArriveByCall()
    {
        var provider = Provider(30);

        var response = await RunAsync(SpecificJob(start: new TimeSpan(8, 5, 0), end: new TimeSpan(12, 0, 0)),
            provider, Request(departTime: new TimeSpan(8, 0, 0)));

        // Ca này đã quá hạn nhận đơn hoặc đã quá giờ nên đi; cả hai đều không được gọi lượt tính ngược.
        Assert.DoesNotContain(provider.Requests, x => x.ArriveAt.HasValue);
        Assert.True(response.Status == "UNAVAILABLE" || response.LatestDepartPassed);
    }

    [Fact]
    public async Task SamePlaceNeedsNoMapCall()
    {
        var provider = Provider(30);
        var request = Request() with { Origin = new JourneyOriginInputDto(21.0285, 105.7786) };

        var response = await RunAsync(SpecificJob(), provider, request);

        var route = Assert.Single(response.Legs[0].Routes);
        Assert.Equal(0, route.DurationMin);
        Assert.Equal(0, route.DistanceMeters);
        Assert.Empty(provider.Requests);
    }

    private static JourneyAfterShiftInputDto Home(
        string? mustArriveByAt = null,
        int buffer = 0,
        string mode = "required",
        string direction = "school-to-home",
        double latitude = 21.05,
        double longitude = 105.80) =>
        new(direction, new JourneyOriginInputDto(latitude, longitude, "Nhà"), mustArriveByAt, mode, buffer);

    private static FakeProvider HomeProvider(int homeMinutes = 20) =>
        new(request => Ok(RouteEstimateBasis.Forecast, Route(request.Origin.IsPrivate ? 30 : homeMinutes)));

    [Fact]
    public async Task AfterShiftLegLeavesWhenTheShiftEnds()
    {
        var provider = HomeProvider();

        var response = await RunAsync(SpecificJob(), provider, Request() with { AfterShift = Home() });

        Assert.Equal(["TO_SHIFT", "AFTER_SHIFT"], response.Legs.Select(x => x.Kind));
        var home = response.Legs[1];
        Assert.Equal("2026-12-29T22:00", home.DepartLocal);
        Assert.Equal("2026-12-29T22:20", response.FinalArrivalLocal);
        Assert.Equal("NOT_SET", Assert.Single(home.Routes).DeadlineStatus);
        Assert.Equal(string.Empty, home.Routes[0].Verdict);
        Assert.Null(response.MeetsDeadline);
        Assert.Equal("Nhà/Trọ", response.AfterShift!.DestinationLabel);
        Assert.Equal(3, provider.Requests.Count);
        var homeRequest = Assert.Single(provider.Requests, x => !x.Origin.IsPrivate);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 22, 0, 0, Vietnam), homeRequest.DepartAt);
        Assert.True(homeRequest.Destination.IsPrivate);
    }

    [Fact]
    public async Task OvernightShiftGoesHomeTheNextDay()
    {
        var provider = HomeProvider();
        var job = SpecificJob(start: new TimeSpan(22, 0, 0), end: new TimeSpan(2, 0, 0));

        var response = await RunAsync(job, provider,
            Request(departTime: new TimeSpan(21, 0, 0)) with { AfterShift = Home() });

        Assert.Equal("2026-12-30T02:00", response.Legs[1].DepartLocal);
        Assert.Equal("2026-12-30T02:20", response.FinalArrivalLocal);
    }

    [Theory]
    [InlineData("2026-12-29T22:20", "MET", 0, true)]
    [InlineData("2026-12-29T22:19", "LATE", -1, false)]
    [InlineData("2026-12-30T01:00", "MET", 160, true)]
    public async Task HomeDeadlineIsChecked(string deadline, string status, int slack, bool meets)
    {
        var response = await RunAsync(SpecificJob(), HomeProvider(),
            Request() with { AfterShift = Home(deadline, mode: "preferred") });

        var route = Assert.Single(response.Legs[1].Routes);
        Assert.Equal(status, route.DeadlineStatus);
        Assert.Equal(slack, route.DeadlineSlackMinutes);
        Assert.Equal(meets, response.MeetsDeadline);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OneFailedLegKeepsTheOther(bool homeFails)
    {
        var provider = new FakeProvider(request => (request.Origin.IsPrivate != homeFails)
            ? TrafficRouteResult.Unavailable(TrafficFallbackReason.ProviderError, "TomTom")
            : Ok(RouteEstimateBasis.Forecast, Route(30)));

        var response = await RunAsync(SpecificJob(), provider,
            Request() with { AfterShift = Home("2026-12-29T23:00") });

        var failed = response.Legs[homeFails ? 1 : 0];
        var working = response.Legs[homeFails ? 0 : 1];
        Assert.Equal(JourneyVerdictCodes.RouteUnavailable, failed.Status);
        Assert.Single(working.Routes);
        Assert.Equal(homeFails ? null : true, response.MeetsDeadline);
    }

    [Theory]
    [InlineData("wrong", 21.05, 105.80, "AfterShift.Direction")]
    [InlineData("home-to-school", 0, 0, "AfterShift.Destination")]
    public async Task InvalidAfterShiftIsRejected(string direction, double latitude, double longitude, string key)
    {
        var request = Request() with { AfterShift = Home(direction: direction, latitude: latitude, longitude: longitude) };

        var error = await Assert.ThrowsAsync<ValidationException>(() => RunAsync(SpecificJob(), Provider(30), request));

        Assert.Contains(key, error.Errors.Keys);
    }

    private static async Task<PlanJourneyRouteResponse> RunAsync(
        Job? job,
        FakeProvider provider,
        PlanJourneyRouteRequest? request = null,
        DateTime? nowUtc = null)
    {
        var handler = Handler(new Repo(job is null ? [] : [job]), provider, nowUtc ?? NowUtc);
        return (await handler.HandleAsync(request ?? Request())).Value!;
    }

    // Không truyền seekerId là khách; khi đó không được tra người dùng hay đơn ứng tuyển.
    private static PlanJourneyRouteHandler Handler(
        Repo repo, ITrafficRouteProvider provider, DateTime nowUtc,
        string? seekerId = null, params JobApplication[] applications) =>
        new(repo, provider, new Clock(nowUtc), new Caller(seekerId),
            SuggestSecondShiftHandlerTests.Fake<IUserRepository>.Of([], ("GetByIdWithRoleAsync",
                () => Task.FromResult<User?>(new User
                {
                    Id = "seeker", AccountStatus = AccountStatus.Active, Role = new Role { Name = "JOBSEEKER" }
                }))),
            SuggestSecondShiftHandlerTests.Fake<IApplicationRepository>.Of([], ("GetSeekerApplicationsAsync",
                () => Task.FromResult<IReadOnlyList<JobApplication>>(applications))));

    private sealed class Caller(string? userId) : ICurrentUser
    {
        public string? UserId => userId;
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => userId is not null;
    }

    private static JobApplication Held(ApplicationStatus status, long jobId = 41, long slotId = 501)
    {
        var row = new JobApplication { JobId = jobId, JobSeekerId = "seeker", JobTimeSlotId = slotId };
        typeof(JobApplication).GetProperty(nameof(JobApplication.Status))!.SetValue(row, status);
        return row;
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending, "OK")]
    [InlineData(ApplicationStatus.Offered, "OK")]
    [InlineData(ApplicationStatus.Confirmed, "OK")]
    [InlineData(ApplicationStatus.Rejected, "UNAVAILABLE")]
    [InlineData(ApplicationStatus.Withdrawn, "UNAVAILABLE")]
    public async Task OnlyALiveApplicationOpensAFilledShift(ApplicationStatus status, string expected)
    {
        var handler = Handler(new Repo([SpecificJob(vacancies: 0)]), Provider(20), NowUtc, "seeker", Held(status));

        var response = (await handler.HandleAsync(Request())).Value!;

        Assert.Equal(expected, response.Status);
    }

    [Theory]
    [InlineData(41, 501, "OK")]
    [InlineData(41, 999, "UNAVAILABLE")]
    [InlineData(77, 501, "UNAVAILABLE")]
    public async Task AHiddenPostingOpensOnlyForTheHolderOfThatShift(long jobId, long slotId, string expected)
    {
        var job = SpecificJob();
        job.IsHidden = true;
        var handler = Handler(new Repo([job]), Provider(20), NowUtc, "seeker",
            Held(ApplicationStatus.Confirmed, jobId, slotId));

        var response = (await handler.HandleAsync(Request())).Value!;

        Assert.Equal(expected, response.Status);
        if (expected != "OK")
        {
            Assert.Equal("Không tìm thấy tin tuyển dụng.", response.StatusText);
            Assert.Equal(string.Empty, response.Title);
        }
    }

    [Fact]
    public async Task TheHeldSecondShiftStaysInTheRouteWhenItIsFull()
    {
        var first = SpecificJob(new(13, 0, 0), new(17, 0, 0));
        var second = SecondJob();
        foreach (var slot in second.JobTimeSlots) slot.Vacancies = 0;
        var handler = Handler(new Repo([first, second]), Provider(20), NowUtc, "seeker",
            Held(ApplicationStatus.Pending, 42, 502));

        var response = (await handler.HandleAsync(new PlanJourneyRouteRequest(
            41, "slot:501", Today, Origin, new TimeSpan(12, 0, 0), "moto", 10, null,
            new SecondShiftInputDto(42, "slot:502", 0)))).Value!;

        Assert.NotNull(response.SecondShift);
        Assert.Null(response.SecondShiftStatusText);
    }

    private static PlanJourneyRouteRequest Request(
        string shiftRef = "slot:501",
        DateOnly? workDate = null,
        TimeSpan? departTime = null) =>
        new(41, shiftRef, workDate ?? Today, Origin, departTime ?? new TimeSpan(17, 0, 0));

    private static FakeProvider Provider(params int[] minutes) =>
        new(_ => Ok(RouteEstimateBasis.Forecast, minutes.Select(x => Route(x)).ToArray()));

    private static TrafficRoute Route(int minutes, DateTimeOffset? departAt = null) =>
        new(9900, minutes, 23, departAt, Polyline, [new TrafficRouteStep("Xuất phát", 100)]);

    private static TrafficRouteResult Ok(RouteEstimateBasis basis, params TrafficRoute[] routes) =>
        new(TrafficRouteStatus.Ok, basis, routes, TrafficFallbackReason.None, "TomTom");

    [Fact]
    public async Task SecondShiftBuildsThreeLegsWithFourProviderCalls()
    {
        var provider = Provider(25);
        var response = await RunSecondAsync(provider, SecondJob());

        Assert.Equal(["TO_SHIFT", "BETWEEN_SHIFTS", "AFTER_SHIFT"], response.Legs.Select(x => x.Kind));
        Assert.Equal(4, provider.Requests.Count);
        var between = response.Legs[1];
        Assert.Equal("2026-12-29T17:00", between.DepartLocal);
        Assert.Equal("2026-12-29T17:25", between.Routes[0].ArriveLocal);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, between.Routes[0].Verdict);
        // 18:00 − 10 phút dự phòng − 25 phút đi.
        Assert.Equal("2026-12-29T17:25", between.LatestDepartLocal);
        var after = response.Legs[2];
        Assert.Equal("2026-12-29T21:00", after.DepartLocal);
        Assert.Equal("2026-12-29T21:25", response.FinalArrivalLocal);
        Assert.True(response.MeetsDeadline);
        Assert.Equal("2026-12-29T18:00", response.SecondShift!.StartLocal);
        Assert.Null(response.SecondShiftStatusText);
    }

    [Theory]
    [InlineData(45, JourneyVerdictCodes.OnTimeWithBuffer)]
    [InlineData(46, JourneyVerdictCodes.ShortBuffer)]
    [InlineData(61, JourneyVerdictCodes.Late)]
    public async Task BetweenShiftsVerdictUsesRestAsTheBuffer(int minutes, string verdict)
    {
        var response = await RunSecondAsync(Provider(minutes), SecondJob(), afterShift: false);
        Assert.Equal(verdict, response.Legs[1].Routes[0].Verdict);
    }

    [Fact]
    public async Task AFullSecondShiftStillReturnsTheFirstJourney()
    {
        var response = await RunSecondAsync(Provider(25), SecondJob(vacancies: 0));

        Assert.Equal(["TO_SHIFT", "AFTER_SHIFT"], response.Legs.Select(x => x.Kind));
        Assert.Null(response.SecondShift);
        Assert.Contains("hết chỗ", response.SecondShiftStatusText);
        Assert.Equal("2026-12-29T17:00", response.Legs[1].DepartLocal);
    }

    // Ca 1 13:00–17:00, bận 17:15–17:45, ca 2 18:00–21:00.
    private static async Task<PlanJourneyRouteResponse> RunMidStopAsync(FakeProvider provider, RouteMidStopDto stop)
    {
        var first = SpecificJob(new(13, 0, 0), new(17, 0, 0));
        var handler = Handler(new Repo([first, SecondJob()]), provider, NowUtc);
        var result = await handler.HandleAsync(new PlanJourneyRouteRequest(
            41, "slot:501", Today, Origin, new TimeSpan(12, 0, 0), "moto", 10, null,
            new SecondShiftInputDto(42, "slot:502", 0, stop)));
        return result.Value;
    }

    [Fact]
    public async Task ASchoolStopSplitsTheMiddleLegInTwo()
    {
        var response = await RunMidStopAsync(Provider(10), new RouteMidStopDto(
            "SCHOOL", new(17, 15, 0), new(17, 45, 0), new JourneyOriginInputDto(21.02, 105.76, "Trường")));

        Assert.Equal(["TO_SHIFT", "TO_MID_STOP", "FROM_MID_STOP"], response.Legs.Select(x => x.Kind));
        Assert.Equal(("2026-12-29T17:00", "2026-12-29T17:05"), (response.Legs[1].DepartLocal, response.Legs[1].LatestDepartLocal));
        Assert.Equal("ON_TIME_WITH_BUFFER", response.Legs[1].Routes[0].Verdict);
        Assert.Equal("2026-12-29T17:45", response.Legs[2].DepartLocal);
        Assert.Equal("ON_TIME_WITH_BUFFER", response.Legs[2].Routes[0].Verdict);
        Assert.Equal(response.Legs[1].ToLatitude, response.Legs[2].FromLatitude);
    }

    [Theory]
    [InlineData(10, "2026-12-29T17:45")] // đi sau giờ bận vẫn kịp
    [InlineData(20, "2026-12-29T17:00")] // đi sau thì trễ, đi trước giờ bận thì kịp
    public async Task StayingPutKeepsOneLegAndPicksTheDepartureThatFits(int minutes, string depart)
    {
        var busyFrom = new TimeSpan(17, 30, 0);
        var response = await RunMidStopAsync(Provider(minutes), new RouteMidStopDto("STAY", busyFrom, new(17, 45, 0)));

        Assert.Equal(["TO_SHIFT", "BETWEEN_SHIFTS"], response.Legs.Select(x => x.Kind));
        Assert.Equal(depart, response.Legs[1].DepartLocal);
    }

    [Fact]
    public async Task AStopWithoutItsLocationIsRejected()
    {
        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            RunMidStopAsync(Provider(10), new RouteMidStopDto("HOME", new(17, 15, 0), new(17, 45, 0))));
        Assert.Contains("SecondShift", error.Errors.Keys);
    }

    private static Job SecondJob(int vacancies = 2)
    {
        var job = SpecificJob(new(18, 0, 0), new(21, 0, 0), vacancies);
        job.Id = 42;
        job.Location = GeoFactory.CreatePoint(new Coordinate(105.79, 21.03));
        var slot = job.JobTimeSlots.Single();
        slot.Id = 502;
        slot.JobId = 42;
        return job;
    }

    private static async Task<PlanJourneyRouteResponse> RunSecondAsync(FakeProvider provider, Job second, bool afterShift = true)
    {
        var first = SpecificJob(new(13, 0, 0), new(17, 0, 0));
        var handler = Handler(new Repo([first, second]), provider, NowUtc);
        var result = await handler.HandleAsync(new PlanJourneyRouteRequest(
            41, "slot:501", Today, Origin, new TimeSpan(12, 0, 0), "moto", 10,
            afterShift ? Home(mustArriveByAt: "2026-12-29T22:00") : null,
            new SecondShiftInputDto(42, "slot:502", 15)));
        return result.Value;
    }

    private static Job BaseJob(JobType type)
    {
        return new Job
        {
            Id = 41,
            Title = "Phục vụ ca tối",
            Address = "Cầu Giấy, Hà Nội",
            Location = GeoFactory.CreatePoint(new Coordinate(105.7786, 21.0285)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            JobType = type,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            ExpiredAtUtc = NowUtc.AddDays(10),
            Recruiter = new Recruiter { Id = "rec-41", CompanyName = "Campus Partner" }
        };
    }

    private static Job SpecificJob(TimeSpan? start = null, TimeSpan? end = null, int vacancies = 2)
    {
        var job = BaseJob(JobType.SpecificShift);
        job.JobTimeSlots =
        [
            new JobTimeSlot
            {
                Id = 501,
                JobId = job.Id,
                Job = job,
                WorkDate = Today,
                StartTime = start ?? new TimeSpan(18, 0, 0),
                EndTime = end ?? new TimeSpan(22, 0, 0),
                Vacancies = vacancies,
                Applications = []
            }
        ];
        return job;
    }

    private static Job RecurringJob(string days)
    {
        var job = BaseJob(JobType.RecurringParttime);
        job.RecurringShifts =
        [
            new JobRecurringShift
            {
                Id = 7,
                JobId = job.Id,
                Job = job,
                ShiftName = "Ca tối",
                DaysOfWeek = days,
                StartTime = new TimeSpan(18, 0, 0),
                EndTime = new TimeSpan(21, 0, 0),
                StartDate = Today,
                EndDate = Today.AddDays(30),
                Vacancies = 2,
                Applications = []
            }
        ];
        return job;
    }

    private sealed class Clock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }

    private sealed class FakeProvider(Func<TrafficRouteRequest, TrafficRouteResult> respond) : ITrafficRouteProvider
    {
        public List<TrafficRouteRequest> Requests { get; } = [];

        public Task<TrafficRouteResult> GetRoutesAsync(
            TrafficRouteRequest request,
            CancellationToken cancellationToken = default)
        {
            request.EnsureValid();
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class Repo(IReadOnlyList<Job> jobs) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(IReadOnlyList<long> jobIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Job>>(jobs.Where(x => jobIds.Contains(x.Id)).ToArray());

        public Task<Job?> GetJobForApplicantJourneyAsync(long jobId, CancellationToken cancellationToken = default) =>
            Task.FromResult(jobs.FirstOrDefault(x => x.Id == jobId));
    }
}
