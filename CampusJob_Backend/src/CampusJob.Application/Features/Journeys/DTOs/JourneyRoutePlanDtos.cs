namespace CampusJob.Application.Features.Journeys.DTOs;

public sealed record PlanJourneyRouteRequest(
    long JobId,
    string ShiftRef,
    DateOnly WorkDate,
    JourneyOriginInputDto Origin,
    TimeSpan DepartTime,
    string TravelMode = "moto",
    int BufferMinutes = 10,
    JourneyAfterShiftInputDto? AfterShift = null,
    SecondShiftInputDto? SecondShift = null);

public sealed record JourneyRouteStepDto(string Text, int DistanceMeters);

public sealed record JourneyRouteOptionDto(
    string RouteId,
    int DistanceMeters,
    int DurationMin,
    int? FreeFlowMin,
    string ArriveLocal,
    string Verdict,
    int? LateMinutes,
    string ReasonText,
    string Polyline,
    IReadOnlyList<JourneyRouteStepDto> Steps,
    // Chỉ có ở chặng sau ca: NOT_SET | MET | LATE và số phút dư so với hạn.
    string? DeadlineStatus = null,
    int? DeadlineSlackMinutes = null);

public sealed record JourneyRouteLegDto(
    string Kind,
    string Status,
    string? StatusText,
    string Basis,
    string? FallbackReason,
    string DepartLocal,
    double FromLatitude,
    double FromLongitude,
    double ToLatitude,
    double ToLongitude,
    IReadOnlyList<JourneyRouteOptionDto> Routes,
    // Chỉ có ở chặng giữa hai ca: giờ rời ca 1 muộn nhất để còn đủ phút dự phòng ở ca 2.
    string? LatestDepartLocal = null);

public sealed record JourneyRouteShiftDto(
    string ShiftRef,
    string? ShiftName,
    DateOnly WorkDate,
    string StartLocal,
    string EndLocal,
    bool IsOvernight,
    RecurringScheduleScopeDto? RecurringScope);

public sealed record PlanJourneyRouteResponse(
    DateTime CalculatedAtUtc,
    long JobId,
    string Title,
    string CompanyName,
    string Address,
    string Status,
    string? StatusText,
    string TravelMode,
    JourneyRouteShiftDto? Shift,
    string? LatestDepartLocal,
    bool LatestDepartPassed,
    IReadOnlyList<JourneyRouteLegDto> Legs,
    string? FinalArrivalLocal = null,
    bool? MeetsDeadline = null,
    JourneyAfterShiftDto? AfterShift = null,
    JourneySecondShiftDto? SecondShift = null,
    string? SecondShiftStatusText = null);
