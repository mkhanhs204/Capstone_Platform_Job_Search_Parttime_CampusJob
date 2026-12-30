using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Journeys.Queries.CheckWeeklyPair;

/// <summary>
/// Kiểm tra từng thứ của một cặp ca. Chặng còn dư nhiều theo ước tính cơ bản thì khỏi gọi dự báo,
/// chặng sát giờ mới dùng dự báo giao thông theo đúng giờ đi của ngày mẫu (BR-JNY-41).
/// </summary>
public sealed class CheckWeeklyPairHandler(
    IJobDiscoveryReadRepository discovery,
    IRouteEstimateProvider routes,
    ITrafficRouteProvider traffic,
    IApplicationRepository applications,
    IJobSeekerRepository seekers,
    IUserRepository users,
    ICurrentUser currentUser,
    IClock clock)
{
    private const string Ok = "OK";
    private const string Ample = "AMPLE";
    private const string Fail = "FAIL";
    private const string Unknown = "UNKNOWN";
    private const string Possible = "POSSIBLE";
    private const string HomeKind = "AFTER_SHIFT";
    private const int AmpleSlackMinutes = 60;
    private const string SamePlaceBasis = "SamePlace";
    private const int MaxParallelForecasts = 3;

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public async Task<Result<WeeklyCheckResponse>> HandleAsync(
        WeeklyCheckRequest request,
        CancellationToken cancellationToken = default)
    {
        var travelMode = Validate(request);
        var nowUtc = clock.UtcNow;
        var date = request.First.WorkDate;

        var jobs = await discovery.GetJobsByIdsForJourneyAsync(
            new[] { request.First.JobId, request.Second.JobId }.Distinct().ToArray(), cancellationToken);
        var (firstListed, _) = await OwnShiftAccess.ResolveAsync(discovery, currentUser, users, applications,
            jobs.FirstOrDefault(x => x.Id == request.First.JobId), request.First.JobId, request.First.ShiftRef,
            nowUtc, cancellationToken);
        var secondListed = jobs.FirstOrDefault(x => x.Id == request.Second.JobId) is { } candidate &&
            JobPublicationRules.IsPublic(candidate, nowUtc) ? candidate : null;
        var (firstJob, firstShift) = Resolve(firstListed, request.First.ShiftRef, date, "First");
        var (secondJob, secondShift) = Resolve(secondListed, request.Second.ShiftRef, date, "Second");

        var calendar = await SeekerCalendarLoader.LoadAsync(
            currentUser, users, applications, seekers,
            DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc)), cancellationToken);
        var days = WeeklyPairPlanner.Build(firstShift.Target, secondShift.Target, date, calendar);

        var answers = (request.MidStops ?? []).GroupBy(x => x.IsoDay).ToDictionary(x => x.Key, x => x.Last().Place);
        var points = new Dictionary<PairStop, RoutePoint>
        {
            [PairStop.FirstJob] = new(firstJob.Location.Y, firstJob.Location.X),
            [PairStop.SecondJob] = new(secondJob.Location.Y, secondJob.Location.X)
        };
        if (request.School is { } school) points[PairStop.School] = new(school.Latitude, school.Longitude, IsPrivate: true);
        if (request.Home is { } home) points[PairStop.Home] = new(home.Latitude, home.Longitude, IsPrivate: true);

        var baseline = new Dictionary<(PairStop, PairStop), int?>();
        async Task<int?> Baseline(PairLegSpec leg)
        {
            if (baseline.TryGetValue((leg.From, leg.To), out var known)) return known;
            var (from, to) = (points[leg.From], points[leg.To]);
            int? minutes = 0;
            if (JourneyShiftLookup.DistanceMeters(from, to) > JourneyShiftLookup.SamePlaceMeters)
            {
                var estimate = (await routes.EstimateOneToManyAsync(from, [to], travelMode, ToOffset(leg.DepartLocal), cancellationToken))
                    .FirstOrDefault();
                minutes = estimate is { Status: RouteLegStatus.Ok } ? estimate.DurationMin : null;
            }

            baseline[(leg.From, leg.To)] = minutes;
            return minutes;
        }

        using var forecasts = new SemaphoreSlim(MaxParallelForecasts);
        async Task<WeeklyCheckLegDto> CheckAsync(PairLegSpec leg, int? estimated)
        {
            if (estimated is { } rough && leg.Slack(rough) >= AmpleSlackMinutes)
                return new(leg.Kind, nameof(RouteEstimateBasis.Baseline), rough, leg.Slack(rough), Ample);
            if (JourneyShiftLookup.DistanceMeters(points[leg.From], points[leg.To]) <= JourneyShiftLookup.SamePlaceMeters)
                return new(leg.Kind, SamePlaceBasis, 0, leg.Slack(0), leg.Slack(0) >= 0 ? Ok : Fail);

            await forecasts.WaitAsync(cancellationToken);
            try
            {
                var result = await traffic.GetRoutesAsync(
                    new TrafficRouteRequest(points[leg.From], points[leg.To], travelMode,
                        DepartAt: ToOffset(leg.DepartLocal), MaxRoutes: 1, IncludeSteps: false),
                    cancellationToken);
                if (result.Status != TrafficRouteStatus.Ok || result.Routes.Count == 0)
                    return new(leg.Kind, nameof(RouteEstimateBasis.Unknown), null, null, Unknown);

                var minutes = result.Routes[0].DurationMin;
                var slack = leg.Slack(minutes);
                return new(leg.Kind, result.Basis.ToString(), minutes, slack, slack >= 0 ? Ok : Fail);
            }
            finally
            {
                forecasts.Release();
            }
        }

        var results = new List<(PairDay Day, List<Task<WeeklyCheckLegDto>> Legs, bool Unanswered)>();
        foreach (var day in days)
        {
            var legs = new List<Task<WeeklyCheckLegDto>>();
            var unanswered = false;
            if (day.First is not null)
            {
                var options = PairLegPlanner.Between(
                    day.First, day.Second, day.BusyBetween, answers.GetValueOrDefault(day.IsoDay), request.RestMinutes);
                unanswered = options.Count == 0;
                if (!unanswered)
                {
                    // Chọn cách đi đầu tiên mà ước tính cơ bản thấy kịp; không cách nào kịp thì kiểm tra cách đầu.
                    var chosen = options[0];
                    foreach (var option in options)
                    {
                        var fits = true;
                        foreach (var leg in option)
                            fits &= await Baseline(leg) is { } minutes && leg.Slack(minutes) >= 0;
                        if (!fits) continue;
                        chosen = option;
                        break;
                    }

                    foreach (var leg in chosen)
                        legs.Add(CheckAsync(leg, await Baseline(leg)));
                }
            }

            if (request.HomeBy is { } homeBy)
            {
                var back = new PairLegSpec(HomeKind, PairStop.SecondJob, PairStop.Home, day.Second.EndLocal,
                    SecondShiftRules.ResolveHomeBy(day.SampleDate, homeBy), 0);
                legs.Add(CheckAsync(back, await Baseline(back)));
            }

            results.Add((day, legs, unanswered));
        }

        await Task.WhenAll(results.SelectMany(x => x.Legs));

        var checkedDays = results.Select(x =>
        {
            var legs = x.Legs.Select(leg => leg.Result).ToArray();
            var verdict = legs.Any(leg => leg.Status == Fail) ? Fail
                : x.Unanswered || legs.Any(leg => leg.Status == Unknown) ? Unknown
                : legs.Any(leg => leg.Status == Ok && leg.Basis != nameof(RouteEstimateBasis.Forecast) &&
                                  leg.Basis != SamePlaceBasis) ? Possible
                : Ok;
            return new WeeklyCheckDayDto(
                x.Day.IsoDay, SuggestSecondShiftHandler.DayLabel(x.Day.IsoDay), x.Day.SampleDate,
                x.Day.First is not null, verdict, legs);
        }).ToArray();

        var failed = checkedDays.Where(x => x.Verdict == Fail).Select(x => x.DayLabel).ToArray();
        var unchecked_ = checkedDays.Where(x => x.Verdict != Ok).Select(x => x.DayLabel).ToArray();
        var (overall, text) = failed.Length > 0
            ? (Fail, $"Không kịp vào {string.Join(", ", failed)}")
            : unchecked_.Length == 0 && checkedDays.Length > 0
                ? (Ok, "Kịp giờ cả tuần")
                : (Possible, $"Có thể hợp cả tuần. Chưa kiểm tra được: {string.Join(", ", unchecked_)}");

        return Result<WeeklyCheckResponse>.Success(new WeeklyCheckResponse(overall, text, checkedDays));
    }

    /// <summary><paramref name="job"/> đã qua kiểm tra quyền xem; null nghĩa là không được dùng.</summary>
    private static (Job Job, JourneyShiftTarget Shift) Resolve(Job? job, string shiftRef, DateOnly date, string field)
    {
        var shift = job is null || job.IsRemote ||
            job.JobType == JobType.ProjectDeadline || !JobDiscoveryLocationRules.IsMappableOnsiteJob(job)
                ? null
                : JourneyShiftLookup.Find(job, shiftRef);
        if (shift is null || !shift.RunsOn(date))
            throw new ValidationException(field, "Ca làm việc không còn hợp lệ.");
        return (job!, shift);
    }

    private static RouteTravelMode Validate(WeeklyCheckRequest? request)
    {
        if (request is null)
            throw new ValidationException("Request", "Yêu cầu kiểm tra không được để trống.");

        var errors = new Dictionary<string, string[]>();
        JourneyRequestRules.ParseTravelMode(request.TravelMode, errors, out var travelMode, out _);

        static bool IsShiftRef(string? value) =>
            JourneyRequestRules.TryParsePrefixedId(value, "slot:") is not null ||
            JourneyRequestRules.TryParsePrefixedId(value, "recurring:") is not null;

        if (request.First is null || request.First.JobId <= 0 || request.First.WorkDate == default ||
            !IsShiftRef(request.First.ShiftRef))
            errors["First"] = ["Ca đầu tiên không hợp lệ."];
        if (request.Second is null || request.Second.JobId <= 0 || !IsShiftRef(request.Second.ShiftRef))
            errors["Second"] = ["Ca thứ hai không hợp lệ."];
        if (!SecondShiftRules.IsAllowedRest(request.RestMinutes))
            errors["RestMinutes"] = ["Thời gian nghỉ phải là 0, 15, 30 hoặc 60 phút."];
        if (request.Home is not null)
        {
            var homeErrors = new Dictionary<string, string[]>();
            JourneyRequestRules.ValidateOrigin(request.Home, homeErrors);
            if (homeErrors.Count > 0) errors["Home"] = ["Tọa độ điểm Nhà/Trọ không hợp lệ."];
        }
        if (request.HomeBy is { } homeBy)
        {
            if (request.Home is null)
                errors["HomeBy"] = ["Chọn điểm Nhà/Trọ để tính giờ về."];
            else if (homeBy < TimeSpan.Zero || homeBy >= TimeSpan.FromHours(24))
                errors["HomeBy"] = ["Giờ về nhà phải nằm trong khoảng 00:00 đến 23:59."];
        }

        SuggestSecondShiftHandler.ValidateMidStops(request.MidStops, request.School, request.Home, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
        return travelMode;
    }

    private static DateTimeOffset ToOffset(DateTime vietnamLocal) =>
        new(DateTime.SpecifyKind(vietnamLocal, DateTimeKind.Unspecified), VietnamOffset);
}
