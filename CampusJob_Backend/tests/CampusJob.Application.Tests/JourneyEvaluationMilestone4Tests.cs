using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public sealed partial class JourneyEvaluationMilestone3Tests
{
    private static readonly DateOnly Friday = new(2026, 11, 27);
    private static readonly JourneyOriginInputDto Home = new(21.0381, 105.8006);

    [Theory]
    [InlineData("required", false)]
    [InlineData("preferred", true)]
    public async Task Milestone4_LinhComparesThreeCafesAndAppliesDeadlineAccordingToItsMode(string mode, bool lateReturnStillMeets)
    {
        var a = BuildSpecificShiftJob(10, "Quán A", 21.0381, 105.7886, [(10, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var b = BuildSpecificShiftJob(11, "Quán B", 21.0381, 105.7906, [(11, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var c = BuildSpecificShiftJob(12, "Quán C", 21.1200, 105.8200, [(12, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var project = BuildSpecificShiftJob(13, "Dự án", 21.0381, 105.7886, []);
        project.JobType = JobType.ProjectDeadline;
        project.Deadline = FixedNowUtc.AddDays(12);
        project.Vacancies = 1;
        project.SalaryType = SalaryType.Project;
        project.Salary = 3_000_000;
        a.Salary = 40_000;
        b.SalaryType = SalaryType.Shift;
        b.Salary = 90_000;
        c.SalaryType = SalaryType.Monthly;
        c.Salary = 6_000_000;

        var provider = new StubRouteProvider((origin, points, _, _) =>
        {
            Assert.True(origin.IsPrivate);
            Assert.Equal([a.Location.X, b.Location.X, c.Location.X, Home.Longitude], points.Select(x => x.Longitude));
            return [Leg(25, 4_000), Leg(20, 3_500), Leg(46, 11_000), Leg(32, 6_000)];
        }, (points, destination) =>
        {
            Assert.True(destination.IsPrivate);
            Assert.Equal(Home.Longitude, destination.Longitude);
            Assert.Equal([a.Location.X, b.Location.X, c.Location.X], points.Select(x => x.Longitude));
            return [Leg(20, 3_000), Leg(50, 8_000), Leg(10, 5_000)];
        });
        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([a, b, c, project]), provider, new StubClock(FixedNowUtc));
        var response = (await handler.HandleAsync(new(
            Targets: [new(12), new(10), new(11), new(13)],
            Origin: VnuOrigin, WorkDate: Friday, DepartTime: new(17, 15, 0),
            AfterShift: new("school-to-home", Home, "2026-11-27T21:45", mode)))).Value!;

        Assert.Equal(7, response.Budget.MatrixElementsPlanned);
        Assert.Equal(2, response.Budget.ProviderCalls);
        var results = response.Results.ToDictionary(job => job.JobId);
        var first = Assert.Single(results[10].Occurrences);
        Assert.Equal("MET", first.AfterShift!.DeadlineStatus);
        Assert.True(first.AfterShift.MeetsRequiredConstraints);
        Assert.Equal(20, first.WaitMinutes);
        Assert.Equal(45, first.AfterShift.TotalTravelMinutes);
        Assert.Equal(13, first.AfterShift.ExtraTravelMinutes);
        Assert.Equal(1000, first.AfterShift.ExtraTravelMeters);
        Assert.Equal(40_000m, first.ComparableHourlySalary);

        var second = Assert.Single(results[11].Occurrences);
        Assert.Equal("LATE", second.AfterShift!.DeadlineStatus);
        Assert.Equal(-5, second.AfterShift.DeadlineSlackMinutes);
        Assert.Equal(lateReturnStillMeets, second.AfterShift.MeetsRequiredConstraints);
        Assert.Equal(30_000m, second.ComparableHourlySalary);

        var third = Assert.Single(results[12].Occurrences);
        Assert.Equal(JourneyVerdictCodes.Late, third.Verdict);
        Assert.False(third.AfterShift!.MeetsRequiredConstraints);
        Assert.Equal("MET", third.AfterShift.DeadlineStatus);
        Assert.Null(third.ComparableHourlySalary);
        Assert.Empty(results[13].Occurrences);
        Assert.Null(results[13].AfterShiftLeg);
    }

    [Fact]
    public async Task Milestone4_ReversesEndpointsAndUsesSaturdayDeadlineForFridayOvernightShift()
    {
        var shift = BuildSpecificShiftJob(20, "Ca đêm", 21.0381, 105.7886, [(20, Friday, new(20, 0, 0), new(0, 30, 0), 1)]);
        var provider = new StubRouteProvider((origin, _, _, _) =>
        {
            Assert.Equal(Home.Longitude, origin.Longitude);
            return [Leg(15, 3_000), Leg(25, 5_000)];
        }, (_, destination) =>
        {
            Assert.Equal(VnuOrigin.Longitude, destination.Longitude);
            return [Leg(20, 3_000)];
        });

        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([shift]), provider, new StubClock(FixedNowUtc));
        var request = new EvaluateJourneyRequest([new(20)], Home, Friday, new(19, 0, 0),
            AfterShift: new("home-to-school", VnuOrigin, "2026-11-28T01:00", BufferMinutes: 10));
        var response = (await handler.HandleAsync(request)).Value!;
        var occurrence = Assert.Single(Assert.Single(response.Results).Occurrences);
        Assert.True(occurrence.IsOvernight);
        Assert.Equal("Trường", response.AfterShift!.DestinationLabel);
        Assert.Equal("2026-11-28T00:30", occurrence.AfterShift!.ShiftEndLocal);
        Assert.Equal("2026-11-28T00:50", occurrence.AfterShift.ArrivalLocal);
        Assert.Equal(0, occurrence.AfterShift.DeadlineSlackMinutes);
        Assert.True(occurrence.AfterShift.MeetsRequiredConstraints);

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(request with
        {
            AfterShift = request.AfterShift! with { MustArriveByAt = "01:00" }
        }));
    }

    [Fact]
    public async Task Milestone4_LimitsBothBatchesTogetherAndKeepsOutOfCorridorResults()
    {
        var far = BuildSpecificShiftJob(30, "Ngoài elip", 21.14, 105.88, [(30, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var near = BuildSpecificShiftJob(31, "Trong elip", 21.039, 105.788, [(31, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var provider = new StubRouteProvider((_, points, _, _) =>
        {
            Assert.Equal([near.Location.X, Home.Longitude], points.Select(point => point.Longitude));
            return [Leg(15, 2000), Leg(25, 4000)];
        }, (points, _) =>
        {
            Assert.Equal(near.Location.X, Assert.Single(points).Longitude);
            return [RouteLegEstimate.Unavailable("stub", FixedNowUtc)];
        });
        var handler = EvaluateJourneyHandler.WithMaxUniqueElements(new StubDiscoveryRepo([far, near]), provider, new StubClock(FixedNowUtc), 3);
        var request = new EvaluateJourneyRequest([new(30), new(31)], VnuOrigin, Friday, new(17, 15, 0),
            AfterShift: new("school-to-home", Home, "2026-11-27T21:45"));
        var response = (await handler.HandleAsync(request)).Value!;
        Assert.Equal(3, response.Budget.MatrixElementsPlanned);
        Assert.Equal(1, response.Budget.UniqueDestinationsSkippedByLimit);
        Assert.Equal(JourneyVerdictCodes.NotEvaluatedLimitReached, response.Results[0].SummaryVerdict);
        var after = Assert.Single(response.Results[1].Occurrences).AfterShift!;
        Assert.Equal("UNKNOWN", after.DeadlineStatus);
        Assert.Null(after.TotalTravelMinutes);
        Assert.Null(after.MeetsRequiredConstraints);

        var resultWithPreferredDeadline = (await handler.HandleAsync(request with
        {
            AfterShift = request.AfterShift! with { DeadlineMode = "preferred" }
        })).Value!;
        var stillUnknown = Assert.Single(resultWithPreferredDeadline.Results[1].Occurrences).AfterShift!;
        Assert.Equal("UNKNOWN", stillUnknown.DeadlineStatus);
        Assert.True(stillUnknown.MeetsRequiredConstraints);
        Assert.Null(stillUnknown.TotalTravelMinutes);
    }

    [Fact]
    public async Task Milestone4_RecurringSessionOnAnotherDayDoesNotInheritAnAbsoluteDeadline()
    {
        var job = BuildRecurringJob(40, "Quán định kỳ", 21.0381, 105.7886, 40, "Ca tối",
            "[5,6]", new(18, 0, 0), new(21, 0, 0), Friday, Friday.AddDays(28), 1);
        var provider = new StubRouteProvider((_, _, _, _) => [Leg(15, 2000), Leg(25, 4000)],
            (_, _) => [Leg(20, 3000)]);
        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var result = (await handler.HandleAsync(new(
            [new(40)], VnuOrigin, Friday, new(17, 15, 0),
            DayDepartures: [new(6, new(17, 15, 0))],
            AfterShift: new("school-to-home", Home, "2026-11-27T21:45")))).Value!;

        var occurrences = Assert.Single(result.Results).Occurrences;
        var firstDay = Assert.Single(occurrences, occurrence => occurrence.WorkDate == Friday).AfterShift!;
        var secondDay = Assert.Single(occurrences, occurrence => occurrence.WorkDate == Friday.AddDays(1)).AfterShift!;
        Assert.True(firstDay.MeetsRequiredConstraints);
        Assert.Equal("2026-11-28T21:20", secondDay.ArrivalLocal);
        Assert.Equal("NOT_APPLICABLE_DATE", secondDay.DeadlineStatus);
        Assert.Null(secondDay.MeetsRequiredConstraints);
    }

    [Theory]
    [InlineData("required", "2026-11-27T21:45")]
    [InlineData("preferred", "2026-11-27T21:45")]
    [InlineData("required", null)]
    public async Task Milestone4_KnownMissingReturnRouteDisqualifiesAnOtherwiseOnTimeShift(string mode, string? deadline)
    {
        var job = BuildSpecificShiftJob(45, "Ca tối", 21.0381, 105.7886, [(45, Friday, new(18, 0, 0), new(21, 0, 0), 1)]);
        var provider = new StubRouteProvider((_, _, _, _) => [Leg(15, 2_000), Leg(25, 4_000)],
            (_, _) => [RouteLegEstimate.NoRoute("stub", FixedNowUtc)]);
        var handler = new EvaluateJourneyHandler(new StubDiscoveryRepo([job]), provider, new StubClock(FixedNowUtc));
        var response = (await handler.HandleAsync(new(
            [new(45)], VnuOrigin, Friday, new(17, 15, 0),
            AfterShift: new("school-to-home", Home, deadline, mode)))).Value!;

        var evaluation = Assert.Single(response.Results);
        var occurrence = Assert.Single(evaluation.Occurrences);
        Assert.Equal(JourneyVerdictCodes.OnTimeWithBuffer, occurrence.Verdict);
        Assert.Equal(JourneyVerdictCodes.NoRoute, evaluation.AfterShiftLeg?.Status);
        Assert.False(occurrence.AfterShift!.MeetsRequiredConstraints);
        Assert.Null(occurrence.AfterShift.TotalTravelMinutes);
    }

    private static RouteLegEstimate Leg(int minutes, int meters) =>
        RouteLegEstimate.BaselineOk(minutes, meters, "stub", FixedNowUtc);
}
