namespace CampusJob.Application.Features.ShiftPairs;

public sealed record CreateShiftPairRequest(
    long PrimaryApplicationId,
    long SecondaryApplicationId,
    int RestMinutes = 15,
    DateTime? PrimaryLeaveAtLocal = null,
    DateTime? SecondaryLeaveAtLocal = null);

public sealed record ShiftPairDto(long PairId, long PrimaryApplicationId, long SecondaryApplicationId, int RestMinutes);

public sealed record PairReminderRequest(bool Enabled, DateTime? LeaveAtLocal = null);

public sealed record PairReminderDto(long PairId, bool Enabled, DateTime? LeaveAtUtc);

/// <param name="Role">PRIMARY, SECONDARY hoặc NONE.</param>
public sealed record OfferPairContextDto(
    long ApplicationId,
    string Role,
    DateTime? EffectiveDeadlineUtc,
    IReadOnlyList<OfferPairItemDto> Pairs);

public sealed record OfferPairItemDto(
    long PairId,
    string Situation,
    long OtherApplicationId,
    string OtherJobTitle,
    string OtherCompanyName,
    string OtherStatus,
    DateTime? OtherDeadlineUtc,
    DateTime? LeaveAtUtc,
    bool ReminderEnabled,
    int RestMinutes,
    int? TravelMin,
    bool? TravelFits,
    bool IsPrimary);
