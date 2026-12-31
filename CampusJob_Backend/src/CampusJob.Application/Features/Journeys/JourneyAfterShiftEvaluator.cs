using System.Globalization;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Journeys.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Journeys;

internal sealed record JourneyAfterShiftEvaluator(
    string Direction,
    RoutePoint Destination,
    DateTime? DeadlineLocal,
    string DeadlineMode,
    int BufferMinutes)
{
    private const string SchoolToHome = "school-to-home";
    private const string HomeToSchool = "home-to-school";
    private const string Required = "required";
    private const string Preferred = "preferred";
    private const double CorridorExtraKm = 3;

    public static JourneyAfterShiftEvaluator? Validate(EvaluateJourneyRequest request) =>
        Validate(request.AfterShift, () => request.WorkDate.ToDateTime(TimeOnly.MinValue).Add(request.DepartTime));

    public static JourneyAfterShiftEvaluator? Validate(JourneyAfterShiftInputDto? input, Func<DateTime> departAtLocal)
    {
        if (input is null) return null;

        var errors = new Dictionary<string, string[]>();
        if (input.Direction is not (SchoolToHome or HomeToSchool))
            errors["AfterShift.Direction"] = ["Chọn chiều Trường → Việc → Nhà hoặc Nhà → Việc → Trường."];
        if (input.Destination is not { } destination ||
            !double.IsFinite(destination.Latitude) || destination.Latitude is < -90 or > 90 ||
            !double.IsFinite(destination.Longitude) || destination.Longitude is < -180 or > 180 ||
            (Math.Abs(destination.Latitude) < 0.0001 && Math.Abs(destination.Longitude) < 0.0001))
            errors["AfterShift.Destination"] = ["Tọa độ điểm đến sau ca không hợp lệ."];
        if (input.DeadlineMode is not (Required or Preferred))
            errors["AfterShift.DeadlineMode"] = ["Chọn hạn bắt buộc hoặc ưu tiên."];
        if (input.BufferMinutes is < 0 or > 180)
            errors["AfterShift.BufferMinutes"] = ["Phút dự phòng sau ca phải từ 0 đến 180 phút."];

        DateTime? deadline = null;
        if (input.MustArriveByAt is { } raw)
        {
            if (!DateTime.TryParseExact(raw, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
                parsed <= departAtLocal())
                errors["AfterShift.MustArriveByAt"] = ["Hạn đến phải gồm ngày và giờ Việt Nam, sau giờ rời đi."];
            else
                deadline = parsed;
        }

        if (errors.Count > 0) throw new ValidationException(errors);

        return new(input.Direction, new RoutePoint(input.Destination.Latitude, input.Destination.Longitude, IsPrivate: true),
            deadline, input.DeadlineMode, input.BufferMinutes);
    }

    public JourneyAfterShiftDto ToDto() =>
        new(Direction, Direction == SchoolToHome ? "Nhà/Trọ" : "Trường",
            DeadlineMode, FormatLocal(DeadlineLocal), BufferMinutes);

    public bool IsInCorridor(RoutePoint origin, RoutePoint job)
    {
        var a = new GeoLocation(origin.Latitude, origin.Longitude);
        var work = new GeoLocation(job.Latitude, job.Longitude);
        var b = new GeoLocation(Destination.Latitude, Destination.Longitude);
        return a.CalculateDistanceKm(work) + work.CalculateDistanceKm(b) <= a.CalculateDistanceKm(b) + CorridorExtraKm;
    }

    public JourneyJobEvaluationDto Enrich(
        JourneyJobEvaluationDto evaluation,
        Job job,
        DateOnly referenceDate,
        RouteLegEstimate? outbound,
        RouteLegEstimate? after,
        RouteLegEstimate? direct)
    {
        if (evaluation.Occurrences.Count == 0) return evaluation;

        return evaluation with
        {
            AfterShiftLeg = after is null ? null : JourneyShiftEvaluator.ToLegDto(after),
            SalaryLabel = JobDiscoverySalaryFormatter.FormatCompact(job.Salary, job.SalaryType),
            Occurrences = evaluation.Occurrences.Select(occurrence => occurrence with
            {
                AfterShift = Evaluate(occurrence, referenceDate, outbound, after, direct),
                ComparableHourlySalary = GetComparableHourlySalary(job, occurrence)
            }).ToArray()
        };
    }

    private JourneyAfterShiftOccurrenceDto Evaluate(
        JourneyOccurrenceEvaluationDto occurrence,
        DateOnly referenceDate,
        RouteLegEstimate? outbound,
        RouteLegEstimate? after,
        RouteLegEstimate? direct)
    {
        var (_, end) = ShiftTimeRules.GetLocalShiftInterval(occurrence.WorkDate, occurrence.StartTime, occurrence.EndTime);
        var outboundHigh = GetDuration(outbound);
        var afterHigh = GetDuration(after);
        var afterLow = afterHigh is { } maximum ? Math.Min(after?.DurationLowMin ?? maximum, maximum) : (int?)null;
        var travelMinutes = outboundHigh + afterHigh;
        var distance = GetDistance(outbound) + GetDistance(after);
        var latest = afterHigh is { } high ? end.AddMinutes(high) : (DateTime?)null;
        var earliest = afterLow is { } low ? end.AddMinutes(low) : (DateTime?)null;
        var deadline = occurrence.WorkDate == referenceDate ? DeadlineLocal : null;
        var desired = deadline?.AddMinutes(-BufferMinutes);
        var status = (DeadlineLocal, desired, latest) switch
        {
            (null, _, _) => "NOT_SET",
            (_, null, _) => "NOT_APPLICABLE_DATE",
            (_, _, null) => "UNKNOWN",
            (_, { } limit, { } arrival) when arrival <= limit => "MET",
            (_, { } limit, _) when earliest <= limit => "AT_RISK_LATE",
            _ => "LATE"
        };

        bool? outboundMeets = occurrence.Verdict switch
        {
            JourneyVerdictCodes.OnTimeWithBuffer => true,
            JourneyVerdictCodes.ShortBuffer or JourneyVerdictCodes.Late or JourneyVerdictCodes.AtRiskLate or
                JourneyVerdictCodes.NoRoute => false,
            _ => null
        };
        var meets = (outboundMeets, DeadlineLocal, DeadlineMode, status) switch
        {
            _ when after?.Status == RouteLegStatus.NoRoute => false,
            (false, _, _, _) => false,
            (null, _, _, _) => (bool?)null,
            (_, null, _, _) or (_, _, Preferred, _) or (_, _, _, "MET") => true,
            (_, _, _, "LATE" or "AT_RISK_LATE") => false,
            _ => null
        };

        return new(
            FormatLocal(end)!, FormatLocal(latest), FormatLocal(earliest), FormatLocal(latest),
            FormatLocal(deadline), desired.HasValue && latest.HasValue ? (int)Math.Floor((desired.Value - latest.Value).TotalMinutes) : null,
            status, meets, travelMinutes, travelMinutes - GetDuration(direct), distance - GetDistance(direct));
    }

    private static decimal? GetComparableHourlySalary(Job job, JourneyOccurrenceEvaluationDto occurrence)
    {
        if (job.Salary is not > 0) return null;
        if (job.SalaryType == SalaryType.Hourly) return job.Salary;
        if (job.SalaryType != SalaryType.Shift) return null;

        var (start, end) = ShiftTimeRules.GetLocalShiftInterval(occurrence.WorkDate, occurrence.StartTime, occurrence.EndTime);
        var minutes = (decimal)(end - start).TotalMinutes;
        return occurrence.StartTime != occurrence.EndTime && minutes > 0 ? job.Salary * 60m / minutes : null;
    }

    private static int? GetDuration(RouteLegEstimate? leg) =>
        leg is { Status: RouteLegStatus.Ok, DurationMin: { } middle } ? leg.DurationHighMin ?? middle : null;

    private static int? GetDistance(RouteLegEstimate? leg) =>
        leg is { Status: RouteLegStatus.Ok } ? leg.DistanceMeters : null;

    private static string? FormatLocal(DateTime? local) =>
        local is { } value
            ? value.ToString(value.Second == 0 ? "yyyy-MM-dd'T'HH:mm" : "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)
            : null;
}
