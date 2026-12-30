using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.CheckWeeklyPair;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

/// <summary>Việc hằng tuần làm ca 2 và lịch bận ở giữa (GĐ 4B). Ngày đang xem là Thứ Ba 29/12/2026.</summary>
public sealed partial class SuggestSecondShiftHandlerTests
{
    private static readonly JourneyOriginInputDto School = new(21.02, 105.76, "Trường");
    private static readonly DateOnly TermEnd = new(2027, 2, 28);

    private static Job Weekly(long id, string days, int start, int end, DateOnly? until = null, double lng = 105.79)
    {
        var job = BaseJob(id, lng, start, end, 2);
        job.JobType = JobType.RecurringParttime;
        job.JobTimeSlots = [];
        job.RecurringShifts =
        [
            new JobRecurringShift
            {
                Id = id * 10, JobId = id, Job = job, DaysOfWeek = days, StartTime = TimeSpan.FromHours(start),
                EndTime = TimeSpan.FromHours(end), // Nhóm ca đã bắt đầu thì không còn nhận đơn mới nên ngày đầu là ngày đang xem.
                StartDate = Today, EndDate = until ?? TermEnd,
                Vacancies = 2, Applications = []
            }
        ];
        return job;
    }

    private static JobSeekerSchedule BusyEvery(ScheduleDay day, int from, int to) => new()
    {
        DayOfWeek = day,
        JobSeekerBusySlots =
        [
            new JobSeekerBusySlot { TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(from), EndTime = TimeSpan.FromHours(to) } }
        ]
    };

    private static JobApplication Target(Job job) => job.JobType == JobType.SpecificShift
        ? new JobApplication { Job = job, JobId = job.Id, JobTimeSlot = job.JobTimeSlots.Single(), JobTimeSlotId = job.JobTimeSlots.Single().Id }
        : new JobApplication { Job = job, JobId = job.Id, JobRecurringShift = job.RecurringShifts.Single(), JobRecurringShiftId = job.RecurringShifts.Single().Id };

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 5)]
    [InlineData(false, true, 5)]
    public void TheFourCombinationsGiveOneDayPerWeekdayOfTheSecondShift(bool firstWeekly, bool secondWeekly, int days)
    {
        var first = firstWeekly ? Weekly(1, "[1,2,3,4,5]", 8, 13) : First(8, 13);
        var second = secondWeekly ? Weekly(2, "[1,2,3,4,5]", 17, 21) : Second(2, 17, 21);

        var built = WeeklyPairPlanner.Build(Target(first), Target(second), Today, null);

        Assert.Equal(days, built.Count);
        Assert.Equal(firstWeekly || !secondWeekly ? days : 1, built.Count(x => x.First is not null));
    }

    [Fact]
    public void AWeekdayWithoutTheFirstShiftKeepsOnlyTheSecond()
    {
        var built = WeeklyPairPlanner.Build(
            Target(Weekly(1, "[1,2,3,4,5]", 8, 13)), Target(Weekly(2, "[1,2,6]", 17, 21)), Today, null);

        Assert.Equal(new[] { 1, 2, 6 }, built.Select(x => x.IsoDay));
        Assert.Null(built.Single(x => x.IsoDay == 6).First);
        Assert.Equal(Today, built.Single(x => x.IsoDay == 2).SampleDate);
    }

    // Ca 1 8–13, bận 14–16, ca 2 17–21, nghỉ 15.
    private static Harness AroundClass()
    {
        var h = new Harness(First(8, 13), Second(2, 17, 21));
        h.Weekly.Add(BusyEvery(ScheduleDay.Tuesday, 14, 16));
        return h;
    }

    [Theory]
    [InlineData(60, 45, 1)]
    [InlineData(61, 45, 0)]
    [InlineData(60, 46, 0)]
    public async Task GoingToSchoolInBetweenChecksBothLegs(int toSchool, int onward, int expected)
    {
        var h = AroundClass();
        h.Routes.MinutesBetween = (from, to) => to.IsPrivate ? toSchool : from.IsPrivate ? onward : 30;

        var response = await h.RunAsync(school: School, midStops: [new(2, "SCHOOL")]);

        Assert.Equal(expected, response.Suggestions.Count);
        Assert.Empty(response.MidStopQuestions);
    }

    [Theory]
    [InlineData(60, 1)]
    [InlineData(61, 0)]
    public async Task StayingPutGoesStraightBeforeOrAfterTheBusyTime(int direct, int expected)
    {
        var h = AroundClass();
        h.Routes.MinutesBetween = (_, _) => direct;

        var response = await h.RunAsync(midStops: [new(2, "STAY")]);

        Assert.Equal(expected, response.Suggestions.Count);
    }

    [Fact]
    public async Task OnlyTheUnansweredWeekdayIsAsked()
    {
        var h = new Harness(Weekly(1, "[1,2,3,4,5]", 8, 13), Weekly(2, "[2,4,5]", 17, 21));
        h.Weekly.AddRange([BusyEvery(ScheduleDay.Tuesday, 14, 16), BusyEvery(ScheduleDay.Thursday, 14, 16),
            BusyEvery(ScheduleDay.Friday, 14, 16)]);
        h.Routes.MinutesBetween = (_, _) => 30;

        var response = await h.RunAsync(firstRef: "recurring:10", school: School,
            midStops: [new(2, "SCHOOL"), new(4, "SCHOOL")]);

        Assert.Empty(response.Suggestions);
        Assert.Equal(1, response.WaitingForAnswer);
        Assert.Equal(new MidStopQuestionDto(5, "Thứ Sáu", "14:00", "16:00"), Assert.Single(response.MidStopQuestions));
    }

    [Fact]
    public async Task AWeeklyPairReportsDaysEndDateAndFortyFiveHoursAWeek()
    {
        var h = new Harness(Weekly(1, "[1,2,3,4,5]", 8, 13, new DateOnly(2027, 1, 31)), Weekly(2, "[1,2,3,4,5]", 17, 21));

        var response = await h.RunAsync(firstRef: "recurring:10");

        var item = Assert.Single(response.Suggestions);
        Assert.Equal("recurring:20", item.ShiftRef);
        Assert.Equal("2027-02-28", item.EndDate);
        Assert.Equal(45 * 60, item.WeeklyMinutes);
        Assert.Equal(5, item.Days.Count);
        Assert.Contains("Hai ca làm song song đến 31/01/2027.", item.Warnings);
    }

    [Theory]
    [InlineData(ScheduleDay.Wednesday, 18, 19)] // trùng giờ ca 2 riêng thứ Tư
    [InlineData(ScheduleDay.Friday, 13, 17)]    // thứ Sáu không còn đường đi kịp
    public async Task OneBadWeekdayDropsTheWholeWeeklyJob(ScheduleDay day, int from, int to)
    {
        var h = new Harness(Weekly(1, "[1,2,3,4,5]", 8, 13), Weekly(2, "[1,2,3,4,5]", 17, 21));
        h.Weekly.Add(BusyEvery(day, from, to));
        h.Routes.MinutesBetween = (_, _) => 61;

        var response = await h.RunAsync(firstRef: "recurring:10", midStops: [new(5, "STAY")]);

        Assert.Equal("EMPTY", response.Status);
    }

    [Fact]
    public async Task AOneDayFirstShiftNeedsTheWeeklyJobToRunThatDay()
    {
        var response = await new Harness(First(), Weekly(2, "[1,3]", 18, 21)).RunAsync();
        Assert.Equal("EMPTY", response.Status);

        var later = Assert.Single((await new Harness(First(), Weekly(2, "[2]", 18, 21)).RunAsync()).Suggestions);
        Assert.Contains("Ca 1 chỉ có ngày 29/12. Ca 2 kéo dài đến 28/02/2027.", later.Warnings);
    }

    [Fact]
    public async Task SpecificBusyDatesOnlyWarnAWeeklyJob()
    {
        var h = new Harness(First(), Weekly(2, "[2]", 18, 21));
        foreach (var date in new[] { new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 12) })
            h.Busy.Add(new JobSeekerSpecificBusyDate
            {
                BusyDate = date, TimeSlot = new TimeSlot { StartTime = new(19, 0, 0), EndTime = new(20, 0, 0) }
            });

        var item = Assert.Single((await h.RunAsync()).Suggestions);

        Assert.Contains("Trùng ngày bận: 05/01, 12/01", item.Warnings);
    }

    [Fact]
    public async Task AConfirmedShiftOnALaterSharedDayDropsTheWeeklyJob()
    {
        var h = new Harness(Weekly(1, "[1,2]", 8, 13), Weekly(2, "[1,2]", 17, 21, lng: 105.80));
        // Ca đã xác nhận khác vào sáng sớm thứ Hai 04/01: ngày đó sẽ thành ba ca.
        h.Applications.Add(Applied(90, 900, ApplicationStatus.Confirmed, new DateOnly(2027, 1, 4), 5, 7));

        var response = await h.RunAsync(firstRef: "recurring:10");

        Assert.Equal("EMPTY", response.Status);
    }

    [Fact]
    public async Task AnAnswerNeedsItsLocation()
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => new Harness(First()).RunAsync(midStops: [new(2, "SCHOOL")]));
        Assert.Contains("MidStops", error.Errors.Keys);
    }

    [Fact]
    public async Task TheWeeklyCheckCallsTheForecastOnlyForTightLegsOfTightDays()
    {
        var traffic = new FakeTraffic(40);
        var roomy = await CheckAsync(Weekly(1, "[1,2,3,4,5]", 8, 13), Weekly(2, "[1,2]", 17, 21, lng: 105.80), traffic, baseline: 20);
        Assert.Equal(("OK", "Kịp giờ cả tuần", 0), (roomy.Overall, roomy.OverallText, traffic.Calls));
        Assert.All(roomy.Days.SelectMany(x => x.Legs), leg => Assert.Equal("AMPLE", leg.Status));

        var tight = await CheckAsync(Weekly(1, "[1,2,3,4,5]", 8, 16), Weekly(2, "[1,2]", 17, 21, lng: 105.80), traffic, baseline: 30);
        Assert.Equal(("Kịp giờ cả tuần", 2), (tight.OverallText, traffic.Calls));
    }

    [Fact]
    public async Task TheWeeklyCheckNamesTheDaysThatFailOrWereNotChecked()
    {
        var late = await CheckAsync(Weekly(1, "[1,2]", 8, 16), Weekly(2, "[1,2]", 17, 21, lng: 105.80), new FakeTraffic(50), baseline: 30);
        Assert.Equal(("FAIL", "Không kịp vào Thứ Hai, Thứ Ba"), (late.Overall, late.OverallText));

        var down = await CheckAsync(Weekly(1, "[2]", 8, 16), Weekly(2, "[1,2]", 17, 21, lng: 105.80),
            new FakeTraffic(30) { Basis = RouteEstimateBasis.Baseline }, baseline: 30);
        // Thứ Hai chỉ có ca 2 nên không có chặng nào phải kiểm tra.
        Assert.Equal("Có thể hợp cả tuần. Chưa kiểm tra được: Thứ Ba", down.OverallText);
        Assert.False(down.Days.Single(x => x.IsoDay == 1).HasFirstShift);
    }

    [Fact]
    public async Task TwoShiftsAtTheSamePlaceNeedNoForecast()
    {
        var traffic = new FakeTraffic(40);
        var same = await CheckAsync(Weekly(1, "[1,2]", 8, 16), Weekly(2, "[1,2]", 17, 21), traffic, baseline: 30);
        Assert.Equal(("Kịp giờ cả tuần", 0), (same.OverallText, traffic.Calls));
        Assert.All(same.Days.SelectMany(x => x.Legs), leg => Assert.Equal((0, 45, "OK"), (leg.DurationMin, leg.SlackMin, leg.Status)));
    }

    private static async Task<WeeklyCheckResponse> CheckAsync(Job first, Job second, FakeTraffic traffic, int baseline)
    {
        var calls = new List<string>();
        var routes = new FakeRoutes { MinutesBetween = (_, _) => baseline };
        var handler = new CheckWeeklyPairHandler(
            new Discovery([first, second]),
            routes,
            traffic,
            Fake<IApplicationRepository>.Of(calls),
            Fake<IJobSeekerRepository>.Of(calls),
            Fake<IUserRepository>.Of(calls),
            new CurrentUser(false),
            new Clock());
        var result = await handler.HandleAsync(new WeeklyCheckRequest(
            new FirstShiftInputDto(1, "recurring:10", Today), new SecondShiftRefDto(2, "recurring:20")));
        return result.Value;
    }

    private sealed class FakeTraffic(int minutes) : ITrafficRouteProvider
    {
        private int _calls;
        public RouteEstimateBasis Basis { get; init; } = RouteEstimateBasis.Forecast;
        public int Calls => _calls;

        public Task<TrafficRouteResult> GetRoutesAsync(TrafficRouteRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(new TrafficRouteResult(TrafficRouteStatus.Ok, Basis,
                [new TrafficRoute(1000, minutes, null, null, "abc", [])], TrafficFallbackReason.None, "fake"));
        }
    }
}
