using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Journeys.DTOs;

public static class JourneyVerdictCodes
{
    public const string OnTimeWithBuffer = "ON_TIME_WITH_BUFFER";
    public const string ShortBuffer = "SHORT_BUFFER";
    public const string Late = "LATE";
    public const string AtRiskLate = "AT_RISK_LATE";
    public const string NoRoute = "NO_ROUTE";
    public const string RouteUnavailable = "ROUTE_UNAVAILABLE";
    public const string NotEvaluatedLimitReached = "NOT_EVALUATED_LIMIT_REACHED";
    public const string NoShiftOnDate = "NO_SHIFT_ON_DATE";
    public const string NotShiftBased = "NOT_SHIFT_BASED";
    public const string Unavailable = "UNAVAILABLE";
}

public sealed record JourneyOriginInputDto(
    double Latitude,
    double Longitude,
    string? Label = null);

public sealed record JourneyTargetInputDto(
    long JobId,
    string? ShiftRef = null);

public sealed record DayDepartureOverrideDto(
    int DayOfWeek, // 1 = T2 .. 6 = T7, 7 = CN
    TimeSpan DepartTime);

public sealed record EvaluateJourneyRequest(
    IReadOnlyList<JourneyTargetInputDto> Targets,
    JourneyOriginInputDto Origin,
    DateOnly WorkDate,
    TimeSpan DepartTime,
    string TravelMode = "moto",
    int BufferMinutes = 10,
    IReadOnlyList<DayDepartureOverrideDto>? DayDepartures = null,
    JourneyAfterShiftInputDto? AfterShift = null);

public sealed record JourneyAfterShiftInputDto(
    string Direction,
    JourneyOriginInputDto Destination,
    string? MustArriveByAt = null,
    string DeadlineMode = "required",
    int BufferMinutes = 0);

public sealed record JourneyAfterShiftDto(
    string Direction,
    string DestinationLabel,
    string DeadlineMode,
    string? MustArriveByAt,
    int BufferMinutes);

public sealed record JourneyAfterShiftOccurrenceDto(
    string ShiftEndLocal,
    string? ArrivalLocal,
    string? ArrivalLowLocal,
    string? ArrivalHighLocal,
    string? MustArriveByAt,
    int? DeadlineSlackMinutes,
    string DeadlineStatus,
    bool? MeetsRequiredConstraints,
    int? TotalTravelMinutes,
    int? ExtraTravelMinutes,
    int? ExtraTravelMeters);

public sealed record JourneyLegEstimateDto(
    string Status,
    int? DurationMin,
    int? DurationLowMin,
    int? DurationHighMin,
    int? DistanceMeters,
    string Basis,
    string BasisLabel,
    string Provider,
    DateTime CalculatedAtUtc,
    string? QualityReason,
    bool FromCache);

public sealed record RecurringScheduleScopeDto(
    DateOnly? CheckedDateFrom,
    DateOnly? CheckedDateTo,
    IReadOnlyList<int> CommittedDaysOfWeek,
    IReadOnlyList<string> CommittedDayLabels,
    IReadOnlyList<int> EvaluatedDaysOfWeek,
    IReadOnlyList<string> EvaluatedDayLabels,
    IReadOnlyList<int> UncheckedDaysOfWeek,
    IReadOnlyList<string> UncheckedDayLabels,
    int MatchedSessionsCount,
    int EvaluatedSessionsCount,
    int TotalWeeklySessionsCount,
    bool IsFullWeeklyScheduleVerified,
    string ScopeNote);

public sealed record JourneyOccurrenceEvaluationDto(
    string ShiftRef,
    string? ShiftName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    bool IsOvernight,
    int RemainingSlots,
    string DepartAtLocal,
    string? ExpectedArrivalLocal,
    string? ExpectedArrivalLowLocal,
    string? ExpectedArrivalHighLocal,
    string DesiredArrivalLocal,
    string ShiftStartLocal,
    string Verdict,
    int? WaitMinutes,
    int? BufferSlackMinutes,
    int? LateMinutes,
    string ReasonText,
    string? WaitNote,
    RecurringScheduleScopeDto? RecurringScope = null,
    JourneyAfterShiftOccurrenceDto? AfterShift = null,
    decimal? ComparableHourlySalary = null);

public sealed record JourneyJobEvaluationDto(
    long JobId,
    string Title,
    string CompanyName,
    string Address,
    JobType JobType,
    string? LocationKey,
    double? Latitude,
    double? Longitude,
    string SummaryVerdict,
    string SummaryReason,
    JourneyLegEstimateDto? OutboundLeg,
    IReadOnlyList<JourneyOccurrenceEvaluationDto> Occurrences,
    DateOnly? NextAvailableWorkDate = null,
    RecurringScheduleScopeDto? RecurringScope = null,
    JourneyLegEstimateDto? AfterShiftLeg = null,
    string? SalaryLabel = null);

public sealed record JourneyBudgetSummaryDto(
    int MaxUniqueMatrixElements,
    int UniqueDestinationsRequested,
    int UniqueDestinationsEvaluated,
    int UniqueDestinationsSkippedByLimit,
    int CacheHits,
    int ProviderCalls,
    int? MatrixElementsPlanned = null);

public sealed record EvaluateJourneyResponse(
    DateTime EvaluatedAtUtc,
    string TravelMode,
    string OriginLabel,
    DateOnly WorkDate,
    string DepartTime,
    int BufferMinutes,
    string EstimateDisclaimer,
    IReadOnlyList<JourneyJobEvaluationDto> Results,
    JourneyBudgetSummaryDto Budget,
    JourneyAfterShiftDto? AfterShift = null);
