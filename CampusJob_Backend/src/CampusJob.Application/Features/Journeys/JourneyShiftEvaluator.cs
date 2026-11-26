using System.Globalization;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Journeys;

/// <summary>
/// Hàm thuần đánh giá khả năng kịp ca 1 chặng (BR-JMAP-07, BR-JMAP-08, BR-JMAP-09):
/// - Không bịa khoảng [low, high] giả khi TrackAsia v1 trả 1 thời lượng Baseline duy nhất.
/// - Phân loại rõ theo 2 mốc giờ đầu ca: desiredArrival = shiftStart - bufferMin và shiftStart.
///   + ON_TIME_WITH_BUFFER: arrival &lt;= shiftStart - bufferMin
///   + SHORT_BUFFER: shiftStart - bufferMin &lt; arrival &lt;= shiftStart (cảnh báo vàng, không báo trễ ca)
///   + LATE: arrival &gt; shiftStart
///   + AT_RISK_LATE: chỉ kích hoạt khi nguồn dữ liệu trả khoảng thực (lowMin &lt; highMin) vắt qua shiftStart
/// - Tách bạch NO_ROUTE, ROUTE_UNAVAILABLE, NOT_EVALUATED_LIMIT_REACHED.
/// - Ca định kỳ luôn tường minh khoảng ngày đã xét, số buổi khớp/tổng buổi tuần và các thứ chưa có giờ đi.
/// </summary>
public static class JourneyShiftEvaluator
{
    public const string BaselineDisclaimer =
        "Ước tính thông thường (chưa tính biến động giao thông theo giờ)";

    public const int LongWaitThresholdMinutes = 45;

    public static string MapBasisLabel(RouteEstimateBasis basis) => basis switch
    {
        RouteEstimateBasis.Baseline => BaselineDisclaimer,
        RouteEstimateBasis.Forecast => "Dự báo giao thông theo khung giờ",
        RouteEstimateBasis.LiveTraffic => "Dữ liệu giao thông trực tiếp",
        _ => "Chưa có dữ liệu tuyến đường"
    };

    public static JourneyLegEstimateDto ToLegDto(RouteLegEstimate leg)
    {
        var status = leg.Status switch
        {
            RouteLegStatus.Ok => "OK",
            RouteLegStatus.NoRoute => JourneyVerdictCodes.NoRoute,
            RouteLegStatus.NotEvaluatedLimitReached => JourneyVerdictCodes.NotEvaluatedLimitReached,
            _ => JourneyVerdictCodes.RouteUnavailable
        };

        return new JourneyLegEstimateDto(
            Status: status,
            DurationMin: leg.DurationMin,
            DurationLowMin: leg.DurationLowMin,
            DurationHighMin: leg.DurationHighMin,
            DistanceMeters: leg.DistanceMeters,
            Basis: leg.Basis.ToString(),
            BasisLabel: MapBasisLabel(leg.Basis),
            Provider: leg.Provider,
            CalculatedAtUtc: leg.CalculatedAtUtc,
            QualityReason: leg.QualityReason,
            FromCache: leg.FromCache);
    }

    public static JourneyOccurrenceEvaluationDto EvaluateSingleOccurrence(
        string shiftRef,
        string? shiftName,
        DateOnly workDate,
        TimeSpan startTime,
        TimeSpan endTime,
        int remainingSlots,
        TimeSpan departTime,
        int bufferMinutes,
        RouteLegEstimate leg,
        RecurringScheduleScopeDto? recurringScope = null)
    {
        var safeBuffer = Math.Max(0, bufferMinutes);
        var departLocal = workDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(departTime);
        var (shiftStartLocal, _) = ShiftTimeRules.GetLocalShiftInterval(workDate, startTime, endTime);
        var desiredArrivalLocal = shiftStartLocal.AddMinutes(-safeBuffer);
        var isOvernight = ShiftTimeRules.IsOvernightShift(startTime, endTime);

        var departLocalStr = FormatLocalTimestamp(departLocal);
        var desiredArrivalStr = FormatLocalTimestamp(desiredArrivalLocal);
        var shiftStartStr = FormatLocalTimestamp(shiftStartLocal);

        if (leg.Status == RouteLegStatus.NotEvaluatedLimitReached)
        {
            return new JourneyOccurrenceEvaluationDto(
                ShiftRef: shiftRef,
                ShiftName: shiftName,
                WorkDate: workDate,
                StartTime: startTime,
                EndTime: endTime,
                IsOvernight: isOvernight,
                RemainingSlots: remainingSlots,
                DepartAtLocal: departLocalStr,
                ExpectedArrivalLocal: null,
                ExpectedArrivalLowLocal: null,
                ExpectedArrivalHighLocal: null,
                DesiredArrivalLocal: desiredArrivalStr,
                ShiftStartLocal: shiftStartStr,
                Verdict: JourneyVerdictCodes.NotEvaluatedLimitReached,
                WaitMinutes: null,
                BufferSlackMinutes: null,
                LateMinutes: null,
                ReasonText: leg.QualityReason ?? "Chưa đánh giá do vượt trần số địa điểm tối đa trong một lượt tính.",
                WaitNote: null,
                RecurringScope: recurringScope);
        }

        if (leg.Status == RouteLegStatus.NoRoute)
        {
            return new JourneyOccurrenceEvaluationDto(
                ShiftRef: shiftRef,
                ShiftName: shiftName,
                WorkDate: workDate,
                StartTime: startTime,
                EndTime: endTime,
                IsOvernight: isOvernight,
                RemainingSlots: remainingSlots,
                DepartAtLocal: departLocalStr,
                ExpectedArrivalLocal: null,
                ExpectedArrivalLowLocal: null,
                ExpectedArrivalHighLocal: null,
                DesiredArrivalLocal: desiredArrivalStr,
                ShiftStartLocal: shiftStartStr,
                Verdict: JourneyVerdictCodes.NoRoute,
                WaitMinutes: null,
                BufferSlackMinutes: null,
                LateMinutes: null,
                ReasonText: leg.QualityReason ?? "Không tìm được tuyến phù hợp cho phương tiện này.",
                WaitNote: null,
                RecurringScope: recurringScope);
        }

        if (leg.Status != RouteLegStatus.Ok || !leg.DurationMin.HasValue)
        {
            return new JourneyOccurrenceEvaluationDto(
                ShiftRef: shiftRef,
                ShiftName: shiftName,
                WorkDate: workDate,
                StartTime: startTime,
                EndTime: endTime,
                IsOvernight: isOvernight,
                RemainingSlots: remainingSlots,
                DepartAtLocal: departLocalStr,
                ExpectedArrivalLocal: null,
                ExpectedArrivalLowLocal: null,
                ExpectedArrivalHighLocal: null,
                DesiredArrivalLocal: desiredArrivalStr,
                ShiftStartLocal: shiftStartStr,
                Verdict: JourneyVerdictCodes.RouteUnavailable,
                WaitMinutes: null,
                BufferSlackMinutes: null,
                LateMinutes: null,
                ReasonText: leg.QualityReason ?? "Chưa tính được thời gian di chuyển.",
                WaitNote: null,
                RecurringScope: recurringScope);
        }

        var loMin = leg.DurationLowMin ?? leg.DurationMin.Value;
        var hiMin = leg.DurationHighMin ?? leg.DurationMin.Value;
        if (hiMin < loMin) (loMin, hiMin) = (hiMin, loMin);

        var arrivalLo = departLocal.AddMinutes(loMin);
        var arrivalHi = departLocal.AddMinutes(hiMin);
        var isGenuineRange = loMin < hiMin;

        var arrivalStr = FormatLocalTimestamp(arrivalHi);
        var arrivalLowStr = FormatLocalTimestamp(arrivalLo);
        var arrivalHighStr = FormatLocalTimestamp(arrivalHi);

        var minutesBeforeShift = (int)Math.Floor((shiftStartLocal - arrivalHi).TotalMinutes);
        var bufferSlack = (int)Math.Floor((desiredArrivalLocal - arrivalHi).TotalMinutes);
        var lateMinutes = arrivalHi > shiftStartLocal
            ? (int)Math.Ceiling((arrivalHi - shiftStartLocal).TotalMinutes)
            : 0;
        var waitMinutes = arrivalHi <= shiftStartLocal
            ? Math.Max(0, minutesBeforeShift)
            : (int?)null;

        string verdict;
        string reasonText;

        if (!isGenuineRange)
        {
            // BR-JMAP-07: Một thời lượng ước tính thông thường trung thực (TrackAsia Baseline)
            if (arrivalHi <= desiredArrivalLocal)
            {
                verdict = JourneyVerdictCodes.OnTimeWithBuffer;
                reasonText = safeBuffer > 0
                    ? $"Dự kiến đến trước ca {minutesBeforeShift} phút, đủ {safeBuffer} phút dự phòng."
                    : $"Dự kiến đến trước ca {minutesBeforeShift} phút.";
            }
            else if (arrivalHi <= shiftStartLocal)
            {
                verdict = JourneyVerdictCodes.ShortBuffer;
                reasonText = minutesBeforeShift == 0
                    ? $"Dự kiến đến đúng giờ vào ca, chưa đủ {safeBuffer} phút dự phòng."
                    : $"Dự kiến đến trước ca {minutesBeforeShift} phút, chưa đủ {safeBuffer} phút dự phòng.";
            }
            else
            {
                verdict = JourneyVerdictCodes.Late;
                reasonText = $"Dự kiến đến sau giờ bắt đầu ca {lateMinutes} phút.";
            }
        }
        else
        {
            // Nguồn dự báo có khoảng thực [lowMin, highMin] (tương thích tương lai)
            if (arrivalHi <= desiredArrivalLocal)
            {
                verdict = JourneyVerdictCodes.OnTimeWithBuffer;
                reasonText = $"Dự kiến đến trước ca ít nhất {minutesBeforeShift} phút, đủ {safeBuffer} phút dự phòng.";
            }
            else if (arrivalHi <= shiftStartLocal)
            {
                verdict = JourneyVerdictCodes.ShortBuffer;
                reasonText = $"Dự kiến đến trước ca {minutesBeforeShift} phút, chưa đủ {safeBuffer} phút dự phòng.";
            }
            else if (arrivalLo <= shiftStartLocal && arrivalHi > shiftStartLocal)
            {
                verdict = JourneyVerdictCodes.AtRiskLate;
                reasonText = $"Có nguy cơ trễ giờ vào ca (dự kiến đến {arrivalLo:HH\\:mm}–{arrivalHi:HH\\:mm}, ca bắt đầu {shiftStartLocal:HH\\:mm}).";
            }
            else
            {
                var minLate = (int)Math.Ceiling((arrivalLo - shiftStartLocal).TotalMinutes);
                verdict = JourneyVerdictCodes.Late;
                reasonText = $"Dự kiến đến sau giờ bắt đầu ca ít nhất {minLate} phút.";
            }
        }

        string? waitNote = null;
        if (waitMinutes is > 0)
        {
            waitNote = waitMinutes.Value >= LongWaitThresholdMinutes
                ? $"Chờ khá lâu (~{waitMinutes.Value} phút trước giờ vào ca)."
                : $"Chờ khoảng {waitMinutes.Value} phút trước giờ vào ca.";
        }

        return new JourneyOccurrenceEvaluationDto(
            ShiftRef: shiftRef,
            ShiftName: shiftName,
            WorkDate: workDate,
            StartTime: startTime,
            EndTime: endTime,
            IsOvernight: isOvernight,
            RemainingSlots: remainingSlots,
            DepartAtLocal: departLocalStr,
            ExpectedArrivalLocal: arrivalStr,
            ExpectedArrivalLowLocal: arrivalLowStr,
            ExpectedArrivalHighLocal: arrivalHighStr,
            DesiredArrivalLocal: desiredArrivalStr,
            ShiftStartLocal: shiftStartStr,
            Verdict: verdict,
            WaitMinutes: waitMinutes,
            BufferSlackMinutes: bufferSlack,
            LateMinutes: lateMinutes > 0 ? lateMinutes : null,
            ReasonText: reasonText,
            WaitNote: waitNote,
            RecurringScope: recurringScope);
    }

    public static int ToIsoDayOfWeek(DateOnly date) =>
        date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    public static string FormatVietnameseWeekday(int isoDay) => isoDay switch
    {
        1 => "T2",
        2 => "T3",
        3 => "T4",
        4 => "T5",
        5 => "T6",
        6 => "T7",
        7 => "CN",
        _ => $"T{isoDay}"
    };

    public static IReadOnlyList<int> ParseCommittedIsoDays(string? daysOfWeekJson)
    {
        if (string.IsNullOrWhiteSpace(daysOfWeekJson))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(daysOfWeekJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return [];

            var set = new SortedSet<int>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var val) && val is >= 1 and <= 7)
                    set.Add(val);
            }
            return set.ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static RecurringScheduleScopeDto BuildRecurringScope(
        IReadOnlyList<int> committedDays,
        IReadOnlyList<(DateOnly Date, int IsoDay, string Verdict)> evaluatedSessions,
        DateOnly referenceDate)
    {
        var committedLabels = committedDays.Select(FormatVietnameseWeekday).ToArray();
        var evaluatedDaySet = evaluatedSessions.Select(x => x.IsoDay).Distinct().OrderBy(x => x).ToArray();
        var evaluatedLabels = evaluatedDaySet.Select(FormatVietnameseWeekday).ToArray();
        var uncheckedDays = committedDays.Where(d => !evaluatedDaySet.Contains(d)).OrderBy(d => d).ToArray();
        var uncheckedLabels = uncheckedDays.Select(FormatVietnameseWeekday).ToArray();

        var totalWeekly = committedDays.Count;
        var evaluatedCount = evaluatedSessions.Count;
        var matchedCount = evaluatedSessions.Count(x => x.Verdict == JourneyVerdictCodes.OnTimeWithBuffer);

        DateOnly? fromDate = evaluatedSessions.Count > 0 ? evaluatedSessions.Min(x => x.Date) : null;
        DateOnly? toDate = evaluatedSessions.Count > 0 ? evaluatedSessions.Max(x => x.Date) : null;

        var isFullVerified = totalWeekly > 0 && uncheckedDays.Length == 0 && evaluatedCount == totalWeekly;

        string scopeNote;
        if (totalWeekly == 0)
        {
            scopeNote = "Nhóm ca định kỳ chưa khai báo thứ làm việc cụ thể.";
        }
        else if (evaluatedCount == 0)
        {
            var refDayLabel = FormatVietnameseWeekday(ToIsoDayOfWeek(referenceDate));
            scopeNote =
                $"Nhóm ca làm vào {string.Join(", ", committedLabels)} (không có buổi vào ngày {referenceDate:dd/MM} · {refDayLabel}). " +
                $"Chưa có dữ liệu giờ đi cho các buổi cam kết: {string.Join(", ", uncheckedLabels)}.";
        }
        else if (uncheckedDays.Length > 0)
        {
            var rangeStr = fromDate == toDate
                ? $"ngày {fromDate:dd/MM}"
                : $"từ {fromDate:dd/MM} đến {toDate:dd/MM}";
            scopeNote =
                $"Đã xét {evaluatedCount}/{totalWeekly} buổi/tuần ({rangeStr}: {string.Join(", ", evaluatedLabels)}, đạt đủ dự phòng {matchedCount}/{evaluatedCount} buổi). " +
                $"Chưa có dữ liệu giờ đi cho: {string.Join(", ", uncheckedLabels)} — chưa đủ căn cứ kết luận phù hợp trọn gói cả nhóm ca.";
        }
        else
        {
            var rangeStr = fromDate == toDate
                ? $"ngày {fromDate:dd/MM}"
                : $"từ {fromDate:dd/MM} đến {toDate:dd/MM}";
            scopeNote =
                $"Đã xét đủ {evaluatedCount}/{totalWeekly} buổi/tuần ({rangeStr}: {string.Join(", ", evaluatedLabels)}), " +
                $"đạt đủ dự phòng {matchedCount}/{totalWeekly} buổi.";
        }

        return new RecurringScheduleScopeDto(
            CheckedDateFrom: fromDate,
            CheckedDateTo: toDate,
            CommittedDaysOfWeek: committedDays,
            CommittedDayLabels: committedLabels,
            EvaluatedDaysOfWeek: evaluatedDaySet,
            EvaluatedDayLabels: evaluatedLabels,
            UncheckedDaysOfWeek: uncheckedDays,
            UncheckedDayLabels: uncheckedLabels,
            MatchedSessionsCount: matchedCount,
            EvaluatedSessionsCount: evaluatedCount,
            TotalWeeklySessionsCount: totalWeekly,
            IsFullWeeklyScheduleVerified: isFullVerified,
            ScopeNote: scopeNote);
    }

    public static int GetVerdictSortRank(string verdict) => verdict switch
    {
        JourneyVerdictCodes.OnTimeWithBuffer => 0,
        JourneyVerdictCodes.ShortBuffer => 1,
        JourneyVerdictCodes.AtRiskLate => 2,
        JourneyVerdictCodes.Late => 3,
        JourneyVerdictCodes.NotShiftBased => 4,
        JourneyVerdictCodes.NoShiftOnDate => 5,
        JourneyVerdictCodes.NoRoute => 6,
        JourneyVerdictCodes.RouteUnavailable => 7,
        JourneyVerdictCodes.NotEvaluatedLimitReached => 8,
        _ => 9
    };

    private static string FormatLocalTimestamp(DateTime local) =>
        local.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
}
