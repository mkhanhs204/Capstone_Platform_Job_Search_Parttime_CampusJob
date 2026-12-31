using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Geo;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys.Queries.PlanJourneyRoute;

/// <summary>
/// Đường đi từ điểm xuất phát đến nơi làm của một ca: tuyến, thời gian theo giờ đi và giờ rời muộn nhất.
/// Kết luận kịp hay trễ dùng chung công thức với API evaluate.
/// </summary>
public sealed class PlanJourneyRouteHandler
{
    private const string StatusOk = "OK";
    private const string StatusUnavailable = "UNAVAILABLE";
    private const string ToShiftKind = "TO_SHIFT";
    private const string AfterShiftKind = "AFTER_SHIFT";
    private const string BetweenShiftsKind = PairLegPlanner.BetweenKind;
    private const string ToMidStopKind = PairLegPlanner.ToMidStopKind;
    private const string FromMidStopKind = PairLegPlanner.FromMidStopKind;
    private const string DeadlineNotSet = "NOT_SET";
    private const string DeadlineMet = "MET";
    private const string DeadlineLate = "LATE";
    private const int PastDepartureGraceMinutes = 5;

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly IJobDiscoveryReadRepository _discoveryRepository;
    private readonly ITrafficRouteProvider _routeProvider;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IApplicationRepository _applications;

    public PlanJourneyRouteHandler(
        IJobDiscoveryReadRepository discoveryRepository,
        ITrafficRouteProvider routeProvider,
        IClock clock,
        ICurrentUser currentUser,
        IUserRepository users,
        IApplicationRepository applications)
    {
        _currentUser = currentUser;
        _users = users;
        _applications = applications;
        _discoveryRepository = discoveryRepository;
        _routeProvider = routeProvider;
        _clock = clock;
    }

    public async Task<Result<PlanJourneyRouteResponse>> HandleAsync(
        PlanJourneyRouteRequest request,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _clock.UtcNow;
        var nowLocal = VietnamTimeHelper.ToVietnamTime(nowUtc);
        var (travelMode, modeText, departUtc) = Validate(request, nowUtc);
        var afterShift = JourneyAfterShiftEvaluator.Validate(
            request.AfterShift,
            () => request.WorkDate.ToDateTime(TimeOnly.MinValue).Add(request.DepartTime));

        long[] jobIds = request.SecondShift is { } wanted && wanted.JobId != request.JobId
            ? [request.JobId, wanted.JobId]
            : [request.JobId];
        var jobs = await _discoveryRepository
            .GetJobsByIdsForJourneyAsync(jobIds, cancellationToken)
            .ConfigureAwait(false);
        var (job, held) = await OwnShiftAccess.ResolveAsync(_discoveryRepository, _currentUser, _users, _applications,
            jobs.FirstOrDefault(x => x.Id == request.JobId), request.JobId, request.ShiftRef, nowUtc, cancellationToken)
            .ConfigureAwait(false);

        // Tin ẩn và tin không tồn tại phải cho phản hồi giống hệt nhau, trừ với người đang giữ ca đó.
        if (job is null)
            return Unavailable(nowUtc, request.JobId, modeText, "Không tìm thấy tin tuyển dụng.");

        if (job.IsRemote)
            return Unavailable(nowUtc, job, modeText, "Việc làm từ xa nên không cần tính đường đi.");
        if (job.JobType == JobType.ProjectDeadline)
            return Unavailable(nowUtc, job, modeText, "Việc theo dự án không có giờ làm cố định nên chưa tính được giờ đi.");
        if (!JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
            return Unavailable(nowUtc, job, modeText, "Tin này chưa có vị trí làm việc chính xác.");

        var shift = JourneyShiftLookup.Find(job, request.ShiftRef);
        if (shift is null)
            return Unavailable(nowUtc, job, modeText, "Không tìm thấy ca làm việc.");

        var remaining = JobAvailability.Remaining(shift.Target, nowUtc);
        if (remaining <= 0 && !held)
            return Unavailable(nowUtc, job, modeText, "Ca này đã hết chỗ hoặc không còn nhận đơn.");
        if (!shift.RunsOn(request.WorkDate))
            return Unavailable(nowUtc, job, modeText, "Ca này không diễn ra vào ngày đã chọn.");

        var (shiftStartLocal, shiftEndLocal) =
            ShiftTimeRules.GetLocalShiftInterval(request.WorkDate, shift.StartTime, shift.EndTime);
        var mustArriveLocal = shiftStartLocal.AddMinutes(-request.BufferMinutes);
        var departLocal = VietnamTimeHelper.ToVietnamTime(departUtc);

        var origin = new RoutePoint(request.Origin.Latitude, request.Origin.Longitude, IsPrivate: true);
        var destination = new RoutePoint(job.Location.Y, job.Location.X);

        var samePlace = JourneyShiftLookup.DistanceMeters(origin, destination) <= JourneyShiftLookup.SamePlaceMeters;
        var outboundTask = GetDepartingRoutesAsync(origin, destination, travelMode, departLocal, cancellationToken);
        var latestTask = !samePlace && mustArriveLocal > nowLocal
            ? _routeProvider.GetRoutesAsync(
                new TrafficRouteRequest(origin, destination, travelMode, ArriveAt: ToOffset(mustArriveLocal),
                    MaxRoutes: 1, IncludeSteps: false),
                cancellationToken)
            : Task.FromResult<TrafficRouteResult>(null!);
        var (secondJob, secondHeld) = request.SecondShift is { } chosen
            ? await OwnShiftAccess.ResolveAsync(_discoveryRepository, _currentUser, _users, _applications,
                jobs.FirstOrDefault(x => x.Id == chosen.JobId), chosen.JobId, chosen.ShiftRef, nowUtc, cancellationToken)
                .ConfigureAwait(false)
            : (null, false);
        var (second, secondStatusText) =
            ResolveSecondShift(request, secondJob, secondHeld, shiftStartLocal, shiftEndLocal, nowUtc);
        var betweenTask = second is null
            ? Task.FromResult<IReadOnlyList<JourneyRouteLegDto>>([])
            : BuildSecondLegsAsync(second, request, destination, shiftEndLocal, travelMode, cancellationToken);
        // Chặng sau ca đi theo giờ tan ca thật của ca cuối, độc lập với chặng đến ca.
        var lastPoint = second?.Point ?? destination;
        var lastEndLocal = second?.Occurrence.EndLocal ?? shiftEndLocal;
        var afterTask = afterShift is null
            ? Task.FromResult<TrafficRouteResult>(null!)
            : GetDepartingRoutesAsync(lastPoint, afterShift.Destination, travelMode, lastEndLocal, cancellationToken);

        await Task.WhenAll(outboundTask, latestTask, betweenTask, afterTask).ConfigureAwait(false);
        var outbound = outboundTask.Result;
        var latestCheck = latestTask.Result;
        var after = afterTask.Result;

        var routes = BuildArrivalRoutes(
            outbound, shift, remaining, request.WorkDate, departLocal, request.BufferMinutes, nowUtc);

        var legs = new List<JourneyRouteLegDto>
        {
            BuildLeg(ToShiftKind, outbound, departLocal, origin, destination, routes)
        };

        legs.AddRange(betweenTask.Result);

        JourneyRouteOptionDto? homeRoute = null;
        if (afterShift is not null)
        {
            var afterRoutes = BuildAfterShiftRoutes(after, afterShift, lastEndLocal);
            legs.Add(BuildLeg(AfterShiftKind, after, lastEndLocal, lastPoint, afterShift.Destination, afterRoutes));
            homeRoute = afterRoutes.FirstOrDefault();
        }

        var latestDepart = ResolveLatestDepart(outbound, latestCheck, mustArriveLocal);

        return Result<PlanJourneyRouteResponse>.Success(new PlanJourneyRouteResponse(
            CalculatedAtUtc: nowUtc,
            JobId: job.Id,
            Title: job.Title,
            CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
            Address: job.Address,
            Status: StatusOk,
            StatusText: null,
            TravelMode: modeText,
            Shift: new JourneyRouteShiftDto(
                shift.ShiftRef,
                shift.Name,
                request.WorkDate,
                Format(shiftStartLocal),
                Format(shiftEndLocal),
                ShiftTimeRules.IsOvernightShift(shift.StartTime, shift.EndTime),
                BuildScope(shift, request.WorkDate, routes)),
            LatestDepartLocal: latestDepart is { } value ? Format(value) : null,
            LatestDepartPassed: mustArriveLocal <= nowLocal || latestDepart < nowLocal,
            Legs: legs,
            FinalArrivalLocal: homeRoute?.ArriveLocal,
            MeetsDeadline: afterShift?.DeadlineLocal is null || homeRoute is null
                ? null
                : homeRoute.DeadlineStatus == DeadlineMet,
            AfterShift: afterShift?.ToDto(),
            SecondShift: second?.Dto,
            SecondShiftStatusText: secondStatusText));
    }

    private sealed record SecondShiftTarget(
        JourneySecondShiftDto Dto,
        ShiftOccurrence Occurrence,
        JourneyShiftTarget Shift,
        RoutePoint Point,
        int Remaining);

    /// <summary>Ca 2 không hợp lệ thì chỉ kèm lý do, hành trình ca 1 vẫn trả đủ.</summary>
    private static (SecondShiftTarget? Second, string? StatusText) ResolveSecondShift(
        PlanJourneyRouteRequest request,
        Job? job,
        bool held,
        DateTime firstStartLocal,
        DateTime firstEndLocal,
        DateTime nowUtc)
    {
        if (request.SecondShift is not { } input) return (null, null);

        if (job is null)
            return (null, "Ca thứ hai không còn nhận đơn.");
        if (job.IsRemote || job.JobType == JobType.ProjectDeadline || !JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
            return (null, "Ca thứ hai phải là việc làm tại chỗ có giờ cố định.");

        var shift = JourneyShiftLookup.Find(job, input.ShiftRef);
        if (shift is null || !shift.RunsOn(request.WorkDate))
            return (null, "Ca thứ hai không diễn ra vào ngày đã chọn.");

        var first = new ShiftOccurrence(request.WorkDate, firstStartLocal, firstEndLocal);
        var occurrence = SecondShiftRules.ToOccurrence(request.WorkDate, shift.StartTime, shift.EndTime);
        if (!SecondShiftRules.IsAfterFirst(first, occurrence))
            return (null, "Ca thứ hai phải bắt đầu sau khi ca đầu tan.");

        var remaining = JobAvailability.Remaining(shift.Target, nowUtc);
        if (remaining <= 0 && !held)
            return (null, "Ca thứ hai đã hết chỗ hoặc không còn nhận đơn.");

        var dto = new JourneySecondShiftDto(
            job.Id,
            job.Title,
            job.Recruiter?.CompanyName ?? string.Empty,
            job.Address,
            shift.ShiftRef,
            shift.Name,
            Format(occurrence.StartLocal),
            Format(occurrence.EndLocal),
            input.RestMinutes);
        return (new SecondShiftTarget(dto, occurrence, shift, new RoutePoint(job.Location.Y, job.Location.X), remaining), null);
    }

    /// <summary>
    /// Các chặng giữa hai ca. Không bận thì đi thẳng; bận mà ở trường hay ở nhà thì ghé qua đó;
    /// bận mà không cần đi đâu thì đi thẳng, chọn đi sau hoặc trước giờ bận.
    /// </summary>
    private async Task<IReadOnlyList<JourneyRouteLegDto>> BuildSecondLegsAsync(
        SecondShiftTarget second,
        PlanJourneyRouteRequest request,
        RoutePoint from,
        DateTime firstEndLocal,
        RouteTravelMode mode,
        CancellationToken cancellationToken)
    {
        var stop = request.SecondShift!.MidStop;
        var start = second.Occurrence.StartLocal;
        var rest = second.Dto.RestMinutes;
        if (stop is null)
            return [await BuildArrivalLegAsync(second, request, BetweenShiftsKind, from, second.Point, firstEndLocal, rest, mode, cancellationToken)];

        var day = request.WorkDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var (busyFrom, busyTo) = (day.Add(stop.BusyFrom), day.Add(stop.BusyTo));

        if (stop.Place == PairLegPlanner.PlaceStay)
        {
            var after = await BuildArrivalLegAsync(second, request, BetweenShiftsKind, from, second.Point, busyTo, rest, mode, cancellationToken);
            var fitsAfter = after.Routes.Count > 0 && after.Routes[0].Verdict == JourneyVerdictCodes.OnTimeWithBuffer;
            if (fitsAfter || busyTo.AddMinutes(rest) > start) return [after];

            var before = await BuildArrivalLegAsync(second, request, BetweenShiftsKind, from, second.Point, firstEndLocal, rest, mode, cancellationToken);
            return before.Routes.Count > 0 && firstEndLocal.AddMinutes(before.Routes[0].DurationMin) <= busyFrom
                ? [before with { LatestDepartLocal = Format(busyFrom.AddMinutes(-before.Routes[0].DurationMin)) }]
                : [after];
        }

        var place = new RoutePoint(stop.Location!.Latitude, stop.Location.Longitude, IsPrivate: true);
        var toStopTask = GetDepartingRoutesAsync(from, place, mode, firstEndLocal, cancellationToken);
        var onwardTask = BuildArrivalLegAsync(second, request, FromMidStopKind, place, second.Point, busyTo, rest, mode, cancellationToken);
        await Task.WhenAll(toStopTask, onwardTask);

        var toStop = toStopTask.Result;
        var toStopRoutes = (toStop.Status == TrafficRouteStatus.Ok ? toStop.Routes : [])
            .Select((route, index) =>
            {
                var arrive = firstEndLocal.AddMinutes(route.DurationMin);
                var late = arrive > busyFrom;
                return new JourneyRouteOptionDto(
                    RouteId: $"r{index}",
                    DistanceMeters: route.DistanceMeters,
                    DurationMin: route.DurationMin,
                    FreeFlowMin: route.FreeFlowMin,
                    ArriveLocal: Format(arrive),
                    Verdict: late ? JourneyVerdictCodes.AtRiskLate : JourneyVerdictCodes.OnTimeWithBuffer,
                    LateMinutes: late ? (int)Math.Ceiling((arrive - busyFrom).TotalMinutes) : null,
                    ReasonText: string.Empty,
                    Polyline: route.Polyline,
                    Steps: route.Steps.Select(x => new JourneyRouteStepDto(x.Text, x.DistanceMeters)).ToArray());
            })
            .ToArray();
        var first = BuildLeg(ToMidStopKind, toStop, firstEndLocal, from, place, toStopRoutes);
        if (toStopRoutes.Length > 0)
            first = first with { LatestDepartLocal = Format(busyFrom.AddMinutes(-toStopRoutes[0].DurationMin)) };

        return [first, onwardTask.Result];
    }

    /// <summary>Đủ nghỉ, thiếu nghỉ nhưng kịp, hay trễ ca 2: cùng công thức với kết luận kịp giờ, phút dự phòng là giờ nghỉ.</summary>
    private async Task<JourneyRouteLegDto> BuildArrivalLegAsync(
        SecondShiftTarget second,
        PlanJourneyRouteRequest request,
        string kind,
        RoutePoint from,
        RoutePoint to,
        DateTime departLocal,
        int restMinutes,
        RouteTravelMode mode,
        CancellationToken cancellationToken)
    {
        var result = await GetDepartingRoutesAsync(from, to, mode, departLocal, cancellationToken);
        var routes = BuildArrivalRoutes(
            result, second.Shift, second.Remaining, request.WorkDate, departLocal, restMinutes, _clock.UtcNow);

        var leg = BuildLeg(kind, result, departLocal, from, to, routes);
        return routes.Count == 0
            ? leg
            : leg with
            {
                LatestDepartLocal = Format(second.Occurrence.StartLocal
                    .AddMinutes(-request.BufferMinutes - routes[0].DurationMin))
            };
    }

    /// <summary>Kết luận kịp giờ của từng tuyến đến một ca, tính bằng đúng công thức của phần đánh giá việc.</summary>
    private static IReadOnlyList<JourneyRouteOptionDto> BuildArrivalRoutes(
        TrafficRouteResult result,
        JourneyShiftTarget shift,
        int remaining,
        DateOnly workDate,
        DateTime departLocal,
        int bufferMinutes,
        DateTime nowUtc)
    {
        if (result.Status != TrafficRouteStatus.Ok)
            return [];

        // departTime tính từ 00:00 của ngày làm, có thể lớn hơn 24 giờ khi giờ đi đã sang ngày sau.
        var departFromWorkDate = departLocal - workDate.ToDateTime(TimeOnly.MinValue);

        return result.Routes.Select((route, index) =>
        {
            var evaluation = JourneyShiftEvaluator.EvaluateSingleOccurrence(
                shift.ShiftRef,
                shift.Name,
                workDate,
                shift.StartTime,
                shift.EndTime,
                remaining,
                departFromWorkDate,
                bufferMinutes,
                new RouteLegEstimate(RouteLegStatus.Ok, route.DurationMin, route.DurationMin, route.DurationMin,
                    route.DistanceMeters, result.Basis, result.Provider, nowUtc));

            return new JourneyRouteOptionDto(
                RouteId: $"r{index}",
                DistanceMeters: route.DistanceMeters,
                DurationMin: route.DurationMin,
                FreeFlowMin: route.FreeFlowMin,
                ArriveLocal: evaluation.ExpectedArrivalLocal!,
                Verdict: evaluation.Verdict,
                LateMinutes: evaluation.LateMinutes,
                ReasonText: evaluation.ReasonText,
                Polyline: route.Polyline,
                Steps: route.Steps.Select(x => new JourneyRouteStepDto(x.Text, x.DistanceMeters)).ToArray());
        }).ToArray();
    }

    private static JourneyRouteLegDto BuildLeg(
        string kind,
        TrafficRouteResult result,
        DateTime departLocal,
        RoutePoint from,
        RoutePoint to,
        IReadOnlyList<JourneyRouteOptionDto> routes)
    {
        var (status, statusText) = result.Status switch
        {
            TrafficRouteStatus.Ok => (StatusOk, (string?)null),
            TrafficRouteStatus.NoRoute => (JourneyVerdictCodes.NoRoute, "Không tìm được đường phù hợp."),
            _ => (JourneyVerdictCodes.RouteUnavailable, "Chưa tính được đường đi.")
        };

        return new JourneyRouteLegDto(
            Kind: kind,
            Status: status,
            StatusText: statusText,
            Basis: result.Status == TrafficRouteStatus.Ok ? result.Basis.ToString() : nameof(RouteEstimateBasis.Unknown),
            FallbackReason: ToFallbackCode(result.FallbackReason),
            DepartLocal: Format(departLocal),
            FromLatitude: from.Latitude,
            FromLongitude: from.Longitude,
            ToLatitude: to.Latitude,
            ToLongitude: to.Longitude,
            Routes: routes);
    }

    /// <summary>Chặng sau ca không có kết luận kịp hay trễ ca, chỉ xét hạn đến nếu ứng viên đặt.</summary>
    private static IReadOnlyList<JourneyRouteOptionDto> BuildAfterShiftRoutes(
        TrafficRouteResult result,
        JourneyAfterShiftEvaluator afterShift,
        DateTime shiftEndLocal)
    {
        if (result.Status != TrafficRouteStatus.Ok)
            return [];

        var latestArrival = afterShift.DeadlineLocal?.AddMinutes(-afterShift.BufferMinutes);

        return result.Routes.Select((route, index) =>
        {
            var arrive = shiftEndLocal.AddMinutes(route.DurationMin);
            var slack = latestArrival is { } limit ? (int)Math.Floor((limit - arrive).TotalMinutes) : (int?)null;
            return new JourneyRouteOptionDto(
                RouteId: $"r{index}",
                DistanceMeters: route.DistanceMeters,
                DurationMin: route.DurationMin,
                FreeFlowMin: route.FreeFlowMin,
                ArriveLocal: Format(arrive),
                Verdict: string.Empty,
                LateMinutes: null,
                ReasonText: string.Empty,
                Polyline: route.Polyline,
                Steps: route.Steps.Select(x => new JourneyRouteStepDto(x.Text, x.DistanceMeters)).ToArray(),
                DeadlineStatus: slack is null ? DeadlineNotSet : slack >= 0 ? DeadlineMet : DeadlineLate,
                DeadlineSlackMinutes: slack);
        }).ToArray();
    }

    private static (RouteTravelMode Mode, string ModeText, DateTime DepartUtc) Validate(
        PlanJourneyRouteRequest? request,
        DateTime nowUtc)
    {
        if (request is null)
            throw new ValidationException("Request", "Yêu cầu xem đường đi không được để trống.");

        var errors = new Dictionary<string, string[]>();
        JourneyRequestRules.ValidateOrigin(request.Origin, errors);
        JourneyRequestRules.ValidateBufferMinutes(request.BufferMinutes, errors);
        JourneyRequestRules.ParseTravelMode(request.TravelMode, errors, out var travelMode, out var modeText);

        if (JourneyRequestRules.TryParsePrefixedId(request.ShiftRef, "slot:") is null &&
            JourneyRequestRules.TryParsePrefixedId(request.ShiftRef, "recurring:") is null)
            errors["ShiftRef"] = ["Ca làm việc không hợp lệ."];
        if (request.SecondShift is { } second &&
            (second.JobId <= 0 ||
             (JourneyRequestRules.TryParsePrefixedId(second.ShiftRef, "slot:") is null &&
              JourneyRequestRules.TryParsePrefixedId(second.ShiftRef, "recurring:") is null) ||
             !SecondShiftRules.IsAllowedRest(second.RestMinutes)))
            errors["SecondShift"] = ["Ca thứ hai không hợp lệ."];
        if (request.SecondShift?.MidStop is { } stop)
        {
            var stopErrors = new Dictionary<string, string[]>();
            var needsLocation = stop.Place is PairLegPlanner.PlaceSchool or PairLegPlanner.PlaceHome;
            if (needsLocation && stop.Location is not null)
                JourneyRequestRules.ValidateOrigin(stop.Location, stopErrors);
            if (!PairLegPlanner.IsPlace(stop.Place) || (needsLocation && stop.Location is null) || stopErrors.Count > 0 ||
                stop.BusyFrom < TimeSpan.Zero || stop.BusyTo > TimeSpan.FromHours(24) || stop.BusyFrom >= stop.BusyTo)
                errors["SecondShift"] = ["Thông tin giờ bận giữa hai ca không hợp lệ."];
        }

        var departUtc = default(DateTime);
        if (request.WorkDate == default)
        {
            errors["WorkDate"] = ["Ngày làm việc cần đánh giá là bắt buộc."];
        }
        else if (request.DepartTime < TimeSpan.Zero || request.DepartTime >= TimeSpan.FromHours(24))
        {
            errors["DepartTime"] = ["Giờ xuất phát phải nằm trong khoảng 00:00 đến 23:59."];
        }
        else
        {
            departUtc = VietnamTimeHelper.GetShiftStartUtc(request.WorkDate, request.DepartTime);
            if (departUtc < nowUtc.AddMinutes(-PastDepartureGraceMinutes))
                errors["DepartTime"] = ["Giờ đi đã qua. Vui lòng chọn giờ khác."];
            else if (departUtc < nowUtc)
                // Dịch vụ bản đồ vẫn nhận giờ đã qua nên tự đổi thành hiện tại, làm tròn lên phút.
                departUtc = new DateTime(
                    (nowUtc.Ticks + TimeSpan.TicksPerMinute - 1) / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute,
                    DateTimeKind.Utc);
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return (travelMode, modeText, departUtc);
    }

    private Task<TrafficRouteResult> GetDepartingRoutesAsync(
        RoutePoint from,
        RoutePoint to,
        RouteTravelMode mode,
        DateTime departLocal,
        CancellationToken cancellationToken)
    {
        if (JourneyShiftLookup.DistanceMeters(from, to) > JourneyShiftLookup.SamePlaceMeters)
            return _routeProvider.GetRoutesAsync(
                new TrafficRouteRequest(from, to, mode, DepartAt: ToOffset(departLocal)),
                cancellationToken);

        var point = PolylineCodec.Encode([(from.Latitude, from.Longitude), (to.Latitude, to.Longitude)]);
        return Task.FromResult(new TrafficRouteResult(
            TrafficRouteStatus.Ok,
            RouteEstimateBasis.Baseline,
            [new TrafficRoute(0, 0, null, null, point, [])],
            TrafficFallbackReason.None,
            "campusjob"));
    }

    /// <summary>Không trộn hai nguồn: dự báo thì lấy giờ đi của lượt tính ngược, ngược lại trừ thời lượng tuyến đề xuất.</summary>
    private static DateTime? ResolveLatestDepart(
        TrafficRouteResult outbound,
        TrafficRouteResult? latestCheck,
        DateTime mustArriveLocal)
    {
        if (outbound.Status != TrafficRouteStatus.Ok || outbound.Routes.Count == 0)
            return null;

        if (outbound.Basis != RouteEstimateBasis.Forecast)
            return mustArriveLocal.AddMinutes(-outbound.Routes[0].DurationMin);

        if (latestCheck is not { Status: TrafficRouteStatus.Ok, Routes.Count: > 0 } ||
            latestCheck.Routes[0].DepartAt is not { } departAt)
            return null;

        var local = departAt.ToOffset(VietnamOffset).DateTime;
        return new DateTime(local.Ticks / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute);
    }

    private static RecurringScheduleScopeDto? BuildScope(
        JourneyShiftTarget shift,
        DateOnly workDate,
        IReadOnlyList<JourneyRouteOptionDto> routes)
    {
        if (shift.CommittedDays.Count == 0)
            return null;

        var verdict = routes.Count > 0 ? routes[0].Verdict : JourneyVerdictCodes.RouteUnavailable;
        return JourneyShiftEvaluator.BuildRecurringScope(
            shift.CommittedDays,
            [(workDate, JourneyShiftEvaluator.ToIsoDayOfWeek(workDate), verdict)],
            workDate);
    }

    private static Result<PlanJourneyRouteResponse> Unavailable(
        DateTime nowUtc,
        long jobId,
        string mode,
        string reason,
        string title = "",
        string company = "",
        string address = "") =>
        Result<PlanJourneyRouteResponse>.Success(new PlanJourneyRouteResponse(
            nowUtc, jobId, title, company, address, StatusUnavailable, reason, mode, null, null, false, []));

    private static Result<PlanJourneyRouteResponse> Unavailable(DateTime nowUtc, Job job, string mode, string reason) =>
        Unavailable(nowUtc, job.Id, mode, reason, job.Title, job.Recruiter?.CompanyName ?? string.Empty, job.Address);

    private static string? ToFallbackCode(TrafficFallbackReason reason) => reason switch
    {
        TrafficFallbackReason.NotConfigured => "NOT_CONFIGURED",
        TrafficFallbackReason.DailyLimitReached => "DAILY_LIMIT",
        TrafficFallbackReason.ProviderError => "PROVIDER_ERROR",
        _ => null
    };

    private static DateTimeOffset ToOffset(DateTime vietnamLocal) =>
        new(DateTime.SpecifyKind(vietnamLocal, DateTimeKind.Unspecified), VietnamOffset);

    private static string Format(DateTime local) =>
        local.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
}
