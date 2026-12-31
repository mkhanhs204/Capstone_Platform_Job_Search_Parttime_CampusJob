using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Journeys.DTOs;

public sealed record FirstShiftInputDto(long JobId, string ShiftRef, DateOnly WorkDate);

public sealed record SuggestSecondShiftRequest(
    FirstShiftInputDto First,
    string TravelMode = "moto",
    int RestMinutes = 15,
    JourneyOriginInputDto? Home = null,
    TimeSpan? HomeBy = null,
    JourneyOriginInputDto? School = null,
    IReadOnlyList<MidStopInputDto>? MidStops = null);

/// <summary>Câu trả lời "Lúc đó bạn ở đâu?" cho một thứ: SCHOOL, HOME hoặc STAY.</summary>
public sealed record MidStopInputDto(int IsoDay, string Place);

public sealed record MidStopQuestionDto(int IsoDay, string DayLabel, string BusyFrom, string BusyTo);

public sealed record PairDayDto(
    int IsoDay, string DayLabel, DateOnly SampleDate, bool HasFirstShift, string? BusyFrom, string? BusyTo);

public sealed record SecondShiftSuggestionDto(
    long JobId,
    string Title,
    string CompanyName,
    string Address,
    double Latitude,
    double Longitude,
    JobType JobType,
    string ShiftRef,
    string? ShiftName,
    DateOnly WorkDate,
    string StartLocal,
    string EndLocal,
    bool IsOvernight,
    int RemainingSlots,
    int TravelMin,
    int? TravelMeters,
    int SlackMin,
    string? HomeArrivalLocal,
    int AddedWorkMinutes,
    // Đi giữa hai ca + về từ ca 2 − về từ ca 1; không có điểm nhà thì chỉ tính đi giữa hai ca.
    int? AddedTravelMin,
    int? LaterHomeMin,
    decimal? AddedPay,
    string SalaryLabel,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<PairDayDto> Days,
    string? EndDate = null,
    int? WeeklyMinutes = null,
    // MATCH | OTHER. Trống khi là khách hoặc chưa khai ngành và lương mong muốn.
    string? FitGroup = null,
    IReadOnlyList<string>? FitReasons = null);

public sealed record SuggestSecondShiftResponse(
    string Status,              // OK | EMPTY | DAY_FULL | NOT_SUPPORTED | ROUTE_UNAVAILABLE
    string? StatusText,
    bool ScheduleChecked,
    int WaitingForAnswer,
    IReadOnlyList<MidStopQuestionDto> MidStopQuestions,
    string EstimateDisclaimer,
    IReadOnlyList<SecondShiftSuggestionDto> Suggestions);

/// <summary>Ca 2 gửi kèm khi xem đường đi.</summary>
public sealed record SecondShiftInputDto(long JobId, string ShiftRef, int RestMinutes = 15, RouteMidStopDto? MidStop = null);

/// <summary>Nơi ứng viên ở trong giờ bận của buổi đang xem. SCHOOL và HOME cần tọa độ.</summary>
public sealed record RouteMidStopDto(string Place, TimeSpan BusyFrom, TimeSpan BusyTo, JourneyOriginInputDto? Location = null);

public sealed record WeeklyCheckRequest(
    FirstShiftInputDto First,
    SecondShiftRefDto Second,
    string TravelMode = "moto",
    int RestMinutes = 15,
    JourneyOriginInputDto? Home = null,
    TimeSpan? HomeBy = null,
    JourneyOriginInputDto? School = null,
    IReadOnlyList<MidStopInputDto>? MidStops = null);

public sealed record SecondShiftRefDto(long JobId, string ShiftRef);

/// <summary>Verdict: OK | FAIL | POSSIBLE | UNKNOWN.</summary>
public sealed record WeeklyCheckDayDto(
    int IsoDay, string DayLabel, DateOnly SampleDate, bool HasFirstShift, string Verdict,
    IReadOnlyList<WeeklyCheckLegDto> Legs);

/// <summary>Status: OK | AMPLE | FAIL | UNKNOWN.</summary>
public sealed record WeeklyCheckLegDto(string Kind, string Basis, int? DurationMin, int? SlackMin, string Status);

public sealed record WeeklyCheckResponse(string Overall, string OverallText, IReadOnlyList<WeeklyCheckDayDto> Days);

public sealed record JourneySecondShiftDto(
    long JobId,
    string Title,
    string CompanyName,
    string Address,
    string ShiftRef,
    string? ShiftName,
    string StartLocal,
    string EndLocal,
    int RestMinutes);
