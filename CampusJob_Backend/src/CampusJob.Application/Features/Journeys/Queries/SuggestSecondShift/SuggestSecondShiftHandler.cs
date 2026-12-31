using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Application.Features.Journeys.Queries.EvaluateJourney;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Domain.ValueObjects;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift;

/// <summary>
/// Gợi ý ca thứ hai trong ngày sau ca đã chọn. Lọc bằng dữ liệu trước, chỉ ước tính đường cho phần còn lại,
/// và chỉ dùng ước tính cơ bản để không tốn lượt của dịch vụ dự báo giao thông.
/// </summary>
public sealed class SuggestSecondShiftHandler(
    IJobDiscoveryReadRepository discovery,
    IRouteEstimateProvider routes,
    IApplicationRepository applications,
    IJobSeekerRepository seekers,
    IUserRepository users,
    ICurrentUser currentUser,
    IClock clock)
{
    private const string StatusOk = "OK";
    private const string StatusEmpty = "EMPTY";
    private const string StatusDayFull = "DAY_FULL";
    private const string StatusNotSupported = "NOT_SUPPORTED";
    private const string StatusRouteUnavailable = "ROUTE_UNAVAILABLE";
    private const string Disclaimer = "Chưa tính kẹt xe. Chọn một ca để xem dự báo.";
    private const string EmptyText = "Không có ca nào vừa giờ sau ca này.";

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public async Task<Result<SuggestSecondShiftResponse>> HandleAsync(
        SuggestSecondShiftRequest request,
        CancellationToken cancellationToken = default)
    {
        var travelMode = Validate(request);
        var nowUtc = clock.UtcNow;
        var date = request.First.WorkDate;
        var today = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc));

        // Ca 1.
        var listed = (await discovery.GetJobsByIdsForJourneyAsync([request.First.JobId], cancellationToken))
            .FirstOrDefault(x => x.Id == request.First.JobId);
        var (job, held) = await OwnShiftAccess.ResolveAsync(discovery, currentUser, users, applications,
            listed, request.First.JobId, request.First.ShiftRef, nowUtc, cancellationToken);
        if (job is null)
            return Done(StatusNotSupported, "Không tìm thấy tin tuyển dụng.");
        if (job.IsRemote || job.JobType == JobType.ProjectDeadline)
            return Done(StatusNotSupported, "Chỉ gợi ý ca thứ hai cho việc làm tại chỗ có giờ cố định.");
        if (!JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
            return Done(StatusNotSupported, "Tin này chưa có vị trí làm việc chính xác.");
        var shift = JourneyShiftLookup.Find(job, request.First.ShiftRef);
        if (shift is null || !shift.RunsOn(date))
            return Done(StatusNotSupported, "Không tìm thấy ca làm việc trong ngày đã chọn.");
        var first = SecondShiftRules.ToOccurrence(date, shift.StartTime, shift.EndTime);

        var calendar = await SeekerCalendarLoader.LoadAsync(
            currentUser, users, applications, seekers, date < today ? date : today, cancellationToken);
        if (!held && JobAvailability.Remaining(shift.Target, nowUtc) <= 0)
            return Done(StatusNotSupported, "Ca này đã hết chỗ hoặc không còn nhận đơn.");

        var scheduleChecked = calendar is not null;
        if (calendar is not null &&
            calendar.ConfirmedShiftsOn(date, shift.Target) >= SecondShiftRules.MaxShiftsPerDay - 1)
            return Done(StatusDayFull, "Ngày này bạn đã có đủ 2 ca.", scheduleChecked);

        SecondShiftPreferences? preferences = null;
        if (calendar is not null)
        {
            var seekerId = currentUser.UserId!;
            preferences = SecondShiftPreferences.From(
                await seekers.GetPreferencesAsync(seekerId, cancellationToken),
                await seekers.GetPreferredCategoriesWithDetailAsync(seekerId, cancellationToken));
        }

        // Ca 2: lọc không cần bản đồ. Lấy cả việc theo ngày lẫn hằng tuần quanh chỗ làm ca 1.
        var origin = new RoutePoint(job.Location.Y, job.Location.X);
        var found = await discovery.GetPublicDiscoveryCandidatesAsync(
            new JobDiscoveryRepositoryQuery(
                new JobSearchCriteriaDto(),
                JobDiscoveryLocationRules.ComputeRadiusBoundingBox(origin.Latitude, origin.Longitude, SecondShiftRules.SearchRadiusKm)),
            nowUtc,
            cancellationToken);
        var candidates = Filter(found.OnsiteJobs, origin, shift, first, request.RestMinutes, calendar, preferences, nowUtc);
        if (candidates.Count == 0)
            return Done(StatusEmpty, EmptyText, scheduleChecked);

        // Thời gian đi, gom theo địa điểm. Mỗi điểm phải tính thêm một cột ma trận nên bị cắt bớt:
        // giữ chỗ có việc hợp trước, rồi mới tới chỗ gần ca 1.
        var home = ToPoint(request.Home);
        var school = ToPoint(request.School);
        var answers = (request.MidStops ?? []).GroupBy(x => x.IsoDay).ToDictionary(x => x.Key, x => x.Last().Place);
        var viaSchool = answers.ContainsValue(PairLegPlanner.PlaceSchool);
        var viaHome = answers.ContainsValue(PairLegPlanner.PlaceHome);
        var columns = 1 + (home is not null ? 1 : 0) + (viaSchool ? 1 : 0) + (viaHome ? 1 : 0);
        var fixedCells = (home is not null ? 1 : 0) + (viaSchool ? 1 : 0);
        var places = candidates
            .GroupBy(x => x.LocationKey)
            .OrderByDescending(x => x.Any(y => y.Fit?.IsMatch == true))
            .ThenByDescending(x => x.Max(y => y.Fit?.Score ?? 0))
            .ThenBy(x => x.First().DistanceMeters)
            .ThenBy(x => x.Key, StringComparer.Ordinal)
            .Take((EvaluateJourneyHandler.DefaultMaxUniqueMatrixElements - fixedCells) / columns)
            .ToArray();
        var points = places.Select(x => x.First().Point).ToArray();

        var departAt = new DateTimeOffset(DateTime.SpecifyKind(first.EndLocal, DateTimeKind.Unspecified), VietnamOffset);
        List<RoutePoint> outward = [.. points];
        var homeIndex = home is null ? -1 : Append(outward, home);
        var schoolIndex = viaSchool ? Append(outward, school!) : -1;
        var betweenTask = routes.EstimateOneToManyAsync(origin, outward, travelMode, departAt, cancellationToken);
        var homeTask = home is null ? NoLegs()
            : routes.EstimateManyToOneAsync(points, home, travelMode, departAt, cancellationToken);
        var fromSchoolTask = viaSchool
            ? routes.EstimateOneToManyAsync(school!, points, travelMode, departAt, cancellationToken)
            : NoLegs();
        var fromHomeTask = viaHome
            ? routes.EstimateOneToManyAsync(home!, points, travelMode, departAt, cancellationToken)
            : NoLegs();
        await Task.WhenAll(betweenTask, homeTask, fromSchoolTask, fromHomeTask);

        var between = betweenTask.Result;
        var returns = homeTask.Result;
        var directHomeMin = homeIndex < 0 ? null : Minutes(between.ElementAtOrDefault(homeIndex));
        var homeByLocal = request.HomeBy is { } value ? SecondShiftRules.ResolveHomeBy(date, value) : (DateTime?)null;

        var matches = new List<(SecondShiftSuggestionDto Dto, SecondShiftFit? Fit, int Travel, DateTime Start, long JobId, long ShiftId)>();
        var questions = new SortedDictionary<int, (DateTime From, DateTime To)>();
        var waiting = 0;
        var anyOk = false;
        var anyFailed = false;

        for (var i = 0; i < places.Length; i++)
        {
            var homeLeg = returns.ElementAtOrDefault(i);
            foreach (var candidate in places[i])
            {
                var samePlace = candidate.DistanceMeters <= JourneyShiftLookup.SamePlaceMeters;
                var directLeg = between.ElementAtOrDefault(i);
                var direct = samePlace ? 0 : Minutes(directLeg);
                anyOk |= direct is not null;
                anyFailed |= !samePlace && (directLeg is null || directLeg.Status == RouteLegStatus.RouteUnavailable);

                int? Travel(PairLegSpec leg) => (leg.From, leg.To) switch
                {
                    (PairStop.FirstJob, PairStop.SecondJob) => direct,
                    (PairStop.FirstJob, PairStop.School) => schoolIndex < 0 ? null : Minutes(between.ElementAtOrDefault(schoolIndex)),
                    (PairStop.FirstJob, PairStop.Home) => directHomeMin,
                    (PairStop.School, PairStop.SecondJob) => Minutes(fromSchoolTask.Result.ElementAtOrDefault(i)),
                    (PairStop.Home, PairStop.SecondJob) => Minutes(fromHomeTask.Result.ElementAtOrDefault(i)),
                    _ => null
                };

                var homeMin = Minutes(homeLeg);
                var homeArrival = homeMin is { } minutes ? candidate.Occurrence.EndLocal.AddMinutes(minutes) : (DateTime?)null;
                // Đã đặt giờ về mà không tính được đường về thì không thể bảo đảm. Giờ ca không đổi giữa các buổi.
                var lateHome = homeByLocal is { } latest && (homeArrival is null || homeArrival > latest);

                var fits = !lateHome;
                var unanswered = new List<PairDay>();
                var viewedTravel = 0;
                var viewedSlack = 0;
                foreach (var day in candidate.Days.Where(x => x.First is not null))
                {
                    if (day.BusyBetween is not null && !answers.ContainsKey(day.IsoDay))
                    {
                        unanswered.Add(day);
                        continue;
                    }

                    var chosen = PairLegPlanner
                        .Between(day.First!, day.Second, day.BusyBetween, answers.GetValueOrDefault(day.IsoDay), request.RestMinutes)
                        .Select(option => option.Select(leg => (Spec: leg, Minutes: Travel(leg))).ToArray())
                        .ToArray();
                    var option = chosen.FirstOrDefault(x => x.All(y => y.Minutes is { } m && y.Spec.Slack(m) >= 0));
                    if (option is null)
                    {
                        fits = false;
                        break;
                    }

                    if (day.SampleDate == date)
                    {
                        viewedTravel = option.Sum(x => x.Minutes!.Value);
                        viewedSlack = option.Min(x => x.Spec.Slack(x.Minutes!.Value));
                    }
                }

                if (!fits) continue;
                if (unanswered.Count > 0)
                {
                    waiting++;
                    foreach (var day in unanswered)
                    {
                        var (from, to) = day.BusyBetween!.Value;
                        var (oldFrom, oldTo) = questions.TryGetValue(day.IsoDay, out var known) ? known : (from, to);
                        questions[day.IsoDay] = (from < oldFrom ? from : oldFrom, to > oldTo ? to : oldTo);
                    }

                    continue;
                }

                var travelMeters = samePlace ? 0 : between.ElementAtOrDefault(i)?.DistanceMeters;
                matches.Add((
                    BuildSuggestion(candidate, viewedTravel, travelMeters, viewedSlack, homeArrival,
                        home is not null, homeMin, directHomeMin, first, shift, today),
                    candidate.Fit,
                    viewedTravel + (homeMin ?? 0),
                    candidate.Occurrence.StartLocal,
                    candidate.Job.Id,
                    candidate.ShiftId));
            }
        }

        // Nhóm hợp trước, điểm cao trước; khách và người chưa khai mong muốn thì chỉ còn đi lại và giờ vào ca.
        var suggestions = matches
            .OrderByDescending(x => x.Fit?.IsMatch ?? false)
            .ThenByDescending(x => x.Fit?.Score ?? 0)
            .ThenBy(x => x.Travel).ThenBy(x => x.Start).ThenBy(x => x.JobId).ThenBy(x => x.ShiftId)
            .Take(SecondShiftRules.MaxSuggestions)
            .Select(x => x.Dto)
            .ToArray();
        var asked = questions
            .Select(x => new MidStopQuestionDto(x.Key, DayLabel(x.Key), Time(x.Value.From), Time(x.Value.To)))
            .ToArray();

        if (suggestions.Length > 0 || asked.Length > 0)
            return Done(StatusOk, null, scheduleChecked, waiting, asked, suggestions);

        return !anyOk && anyFailed
            ? Done(StatusRouteUnavailable, "Chưa tính được đường đi.", scheduleChecked)
            : Done(StatusEmpty, EmptyText, scheduleChecked);
    }

    private sealed record Candidate(
        Job Job,
        JourneyShiftTarget Shift,
        ShiftOccurrence Occurrence,
        IReadOnlyList<PairDay> Days,
        RoutePoint Point,
        string LocationKey,
        double DistanceMeters,
        int Remaining,
        IReadOnlyList<DateOnly> BusyDates,
        SecondShiftFit? Fit)
    {
        public long ShiftId => Shift.Target.JobTimeSlotId ?? Shift.Target.JobRecurringShiftId ?? 0;
    }

    private List<Candidate> Filter(
        IReadOnlyList<Job> jobs,
        RoutePoint origin,
        JourneyShiftTarget firstShift,
        ShiftOccurrence first,
        int restMinutes,
        SeekerCalendar? calendar,
        SecondShiftPreferences? preferences,
        DateTime nowUtc)
    {
        var items = new List<Candidate>();
        var date = first.WorkDate;
        var today = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc));

        foreach (var job in jobs)
        {
            if (job.JobType == JobType.ProjectDeadline || job.IsRemote || !JobPublicationRules.IsPublic(job, nowUtc) ||
                !JobDiscoveryLocationRules.IsMappableOnsiteJob(job))
                continue;
            var point = new RoutePoint(job.Location.Y, job.Location.X);
            var distance = JourneyShiftLookup.DistanceMeters(origin, point);
            if (distance > SecondShiftRules.SearchRadiusKm * 1000) continue;
            var (_, _, key) = JobDiscoveryLocationRules.BuildLocationKey(point.Latitude, point.Longitude);
            var fit = preferences?.Evaluate(job, new GeoLocation(origin.Latitude, origin.Longitude));

            var shifts = job.JobType == JobType.SpecificShift
                ? job.JobTimeSlots
                    .Where(slot => slot.WorkDate == date && ShiftTimeRules.IsValidShift(slot.WorkDate, slot.StartTime, slot.EndTime))
                    .Select(slot => JourneyShiftLookup.ForSlot(job, slot))
                : job.RecurringShifts
                    .Where(group => ShiftTimeRules.IsValidTimeBounds(group.StartTime, group.EndTime))
                    .Select(group => JourneyShiftLookup.Find(job, $"recurring:{group.Id}")!);

            foreach (var shift in shifts)
            {
                var target = shift.Target;
                if (!shift.RunsOn(date)) continue;
                var occurrence = SecondShiftRules.ToOccurrence(date, shift.StartTime, shift.EndTime);
                if (!SecondShiftRules.IsAfterFirst(first, occurrence)) continue;

                var days = WeeklyPairPlanner.Build(firstShift.Target, target, date, calendar);
                // Mọi thứ có cả hai ca đều phải vào sau khi ca 1 tan và còn đủ giờ nghỉ.
                if (days.Any(x => x.First is not null && (!SecondShiftRules.IsAfterFirst(x.First, x.Second) ||
                        (x.Second.StartLocal - x.First.EndLocal).TotalMinutes < restMinutes)))
                    continue;

                var remaining = JobAvailability.Remaining(target, nowUtc);
                if (remaining <= 0) continue;

                var busyDates = Array.Empty<DateOnly>();
                if (calendar is not null)
                {
                    var last = target.JobRecurringShift?.EndDate ?? date;
                    if (calendar.HasApplied(job.Id, target.JobTimeSlotId, target.JobRecurringShiftId) ||
                        calendar.ConflictsWithConfirmed(target, null) ||
                        calendar.ConflictsWithWeekly(target, date, last) ||
                        ExceedsDailyLimit(calendar, firstShift.Target, target, today))
                        continue;

                    var hits = calendar.SpecificDatesHit(target).Where(day => day >= today).ToArray();
                    // Ca theo ngày trùng ngày bận thì loại; việc hằng tuần chỉ cảnh báo (BR-JNY-38).
                    if (hits.Length > 0 && target.JobRecurringShift is null) continue;
                    busyDates = hits;
                }

                items.Add(new Candidate(job, shift, occurrence, days, point, key, distance, remaining, busyDates, fit));
            }
        }

        return items;
    }

    /// <summary>Có buổi nào của ca 2 mà tính cả ca 1 và các ca đã xác nhận khác thì quá 2 ca trong ngày.</summary>
    private static bool ExceedsDailyLimit(SeekerCalendar calendar, JobApplication first, JobApplication second, DateOnly today) =>
        WeeklyPairPlanner.Occurrences(second, today).Any(date =>
            calendar.ConfirmedShiftsOn(date, first) + (WeeklyPairPlanner.Runs(first, date) ? 1 : 0) >=
            SecondShiftRules.MaxShiftsPerDay);

    private static SecondShiftSuggestionDto BuildSuggestion(
        Candidate candidate,
        int travelMin,
        int? travelMeters,
        int slack,
        DateTime? homeArrival,
        bool hasHome,
        int? homeMin,
        int? directHomeMin,
        ShiftOccurrence first,
        JourneyShiftTarget firstShift,
        DateOnly today)
    {
        var (job, occurrence, shift) = (candidate.Job, candidate.Occurrence, candidate.Shift);
        var workMinutes = (int)(occurrence.EndLocal - occurrence.StartLocal).TotalMinutes;
        var addedTravel = !hasHome
            ? travelMin
            : homeMin is { } back && directHomeMin is { } direct ? travelMin + back - direct : (int?)null;
        var laterHome = homeArrival is { } arrival && directHomeMin is { } directMin
            ? (int)(arrival - first.EndLocal.AddMinutes(directMin)).TotalMinutes
            : (int?)null;
        decimal? addedPay = job.Salary is not { } salary || salary <= 0 ? null : job.SalaryType switch
        {
            SalaryType.Hourly => Math.Round(salary * workMinutes / 60m, 0, MidpointRounding.AwayFromZero),
            SalaryType.Shift or SalaryType.Daily => salary,
            _ => null
        };

        var warnings = new List<string>();
        if (hasHome && homeMin is null) warnings.Add("Chưa tính được đường về nhà.");
        var group = shift.Target.JobRecurringShift;
        var firstGroup = firstShift.Target.JobRecurringShift;
        if (group is not null)
        {
            if (firstGroup is null)
                warnings.Add($"Ca 1 chỉ có ngày {first.WorkDate:dd'/'MM}. Ca 2 kéo dài đến {group.EndDate:dd'/'MM'/'yyyy}.");
            else if (firstGroup.EndDate != group.EndDate)
            {
                var together = firstGroup.EndDate < group.EndDate ? firstGroup.EndDate : group.EndDate;
                warnings.Add($"Hai ca làm song song đến {together:dd'/'MM'/'yyyy}.");
            }
        }

        if (candidate.BusyDates.Count > 0)
        {
            var listed = string.Join(", ", candidate.BusyDates.Take(5).Select(x => x.ToString("dd'/'MM", CultureInfo.InvariantCulture)));
            var more = candidate.BusyDates.Count > 5 ? $" và {candidate.BusyDates.Count - 5} ngày khác" : string.Empty;
            warnings.Add($"Trùng ngày bận: {listed}{more}");
        }

        int? weeklyMinutes = null;
        if (group is not null)
        {
            weeklyMinutes = workMinutes * shift.CommittedDays.Count;
            if (firstGroup is not null)
                weeklyMinutes += (int)(first.EndLocal - first.StartLocal).TotalMinutes * firstShift.CommittedDays.Count;
        }

        return new SecondShiftSuggestionDto(
            job.Id,
            job.Title,
            job.Recruiter?.CompanyName ?? string.Empty,
            job.Address,
            candidate.Point.Latitude,
            candidate.Point.Longitude,
            job.JobType,
            shift.ShiftRef,
            shift.Name,
            occurrence.WorkDate,
            Format(occurrence.StartLocal),
            Format(occurrence.EndLocal),
            ShiftTimeRules.IsOvernightShift(shift.StartTime, shift.EndTime),
            candidate.Remaining,
            travelMin,
            travelMeters,
            slack,
            homeArrival is { } value ? Format(value) : null,
            workMinutes,
            addedTravel,
            laterHome,
            addedPay,
            JobDiscoverySalaryFormatter.FormatCompact(job.Salary, job.SalaryType),
            warnings,
            candidate.Days.Select(day => new PairDayDto(
                day.IsoDay,
                DayLabel(day.IsoDay),
                day.SampleDate,
                day.First is not null,
                day.BusyBetween is { } busy ? Time(busy.Start) : null,
                day.BusyBetween is { } until ? Time(until.End) : null)).ToArray(),
            group?.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            weeklyMinutes,
            candidate.Fit?.Group,
            candidate.Fit?.Reasons);
    }

    private static RouteTravelMode Validate(SuggestSecondShiftRequest? request)
    {
        if (request is null)
            throw new ValidationException("Request", "Yêu cầu gợi ý không được để trống.");

        var errors = new Dictionary<string, string[]>();
        JourneyRequestRules.ParseTravelMode(request.TravelMode, errors, out var travelMode, out _);

        if (request.First is null || request.First.JobId <= 0 || request.First.WorkDate == default ||
            (JourneyRequestRules.TryParsePrefixedId(request.First.ShiftRef, "slot:") is null &&
             JourneyRequestRules.TryParsePrefixedId(request.First.ShiftRef, "recurring:") is null))
            errors["First"] = ["Ca đầu tiên không hợp lệ."];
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

        ValidateMidStops(request.MidStops, request.School, request.Home, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
        return travelMode;
    }

    internal static void ValidateMidStops(
        IReadOnlyList<MidStopInputDto>? midStops,
        JourneyOriginInputDto? school,
        JourneyOriginInputDto? home,
        IDictionary<string, string[]> errors)
    {
        if (school is not null)
        {
            var schoolErrors = new Dictionary<string, string[]>();
            JourneyRequestRules.ValidateOrigin(school, schoolErrors);
            if (schoolErrors.Count > 0) errors["School"] = ["Tọa độ điểm Trường không hợp lệ."];
        }

        if (midStops is null) return;
        if (midStops.Count > 7 || midStops.Any(x => x.IsoDay is < 1 or > 7 || !PairLegPlanner.IsPlace(x.Place)))
            errors["MidStops"] = ["Câu trả lời về giờ bận không hợp lệ."];
        else if (school is null && midStops.Any(x => x.Place == PairLegPlanner.PlaceSchool))
            errors["MidStops"] = ["Chọn điểm Trường để tính đường trong giờ bận."];
        else if (home is null && midStops.Any(x => x.Place == PairLegPlanner.PlaceHome))
            errors["MidStops"] = ["Chọn điểm Nhà/Trọ để tính đường trong giờ bận."];
    }

    private static RoutePoint? ToPoint(JourneyOriginInputDto? place) =>
        place is null ? null : new RoutePoint(place.Latitude, place.Longitude, IsPrivate: true);

    private static int Append(List<RoutePoint> points, RoutePoint point)
    {
        points.Add(point);
        return points.Count - 1;
    }

    private static Task<IReadOnlyList<RouteLegEstimate>> NoLegs() => Task.FromResult<IReadOnlyList<RouteLegEstimate>>([]);

    internal static string DayLabel(int isoDay) => isoDay switch
    {
        1 => "Thứ Hai", 2 => "Thứ Ba", 3 => "Thứ Tư", 4 => "Thứ Năm", 5 => "Thứ Sáu", 6 => "Thứ Bảy", _ => "Chủ nhật"
    };

    private static string Time(DateTime local) => local.ToString("HH':'mm", CultureInfo.InvariantCulture);

    private static int? Minutes(RouteLegEstimate? leg) =>
        leg is { Status: RouteLegStatus.Ok, DurationMin: { } minutes } ? minutes : null;

    private static string Format(DateTime local) =>
        local.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    private static Result<SuggestSecondShiftResponse> Done(
        string status,
        string? text,
        bool scheduleChecked = false,
        int waiting = 0,
        IReadOnlyList<MidStopQuestionDto>? questions = null,
        IReadOnlyList<SecondShiftSuggestionDto>? suggestions = null) =>
        Result<SuggestSecondShiftResponse>.Success(new SuggestSecondShiftResponse(
            status, text, scheduleChecked, waiting, questions ?? [], Disclaimer, suggestions ?? []));
}
