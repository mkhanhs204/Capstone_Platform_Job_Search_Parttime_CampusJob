using CampusJob.Application.Common.Time;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers;

public sealed record OfferResponseWindow(
    bool HasValidOfferTerms,
    DateTime? EffectiveDeadlineUtc,
    bool IsExpired,
    bool CanRespond);

public static class OfferDeadlinePolicy
{
    public static readonly TimeSpan ResponsePeriod = TimeSpan.FromHours(12);
    public static bool IsValidShift(CampusJob.Domain.Entities.JobTimeSlot? shift) => shift is not null &&
        shift.WorkDate != DateOnly.MinValue && shift.StartTime >= TimeSpan.Zero &&
        shift.EndTime < TimeSpan.FromDays(1) && shift.StartTime < shift.EndTime;

    public static OfferResponseWindow Evaluate(ApplicationEntity application, DateTime nowUtc)
    {
        var invalid = new OfferResponseWindow(false, null, application.Status == ApplicationStatus.OfferExpired, false);
        var shift = application.JobTimeSlot;
        if (!IsValidShift(shift) ||
            application.OfferedAtUtc is not { } offeredAt || application.OfferExpiresAtUtc is not { } expiresAt)
            return invalid;

        // MySQL DATETIME may materialize as Unspecified. These columns store UTC, not local time.
        offeredAt = DateTime.SpecifyKind(offeredAt, DateTimeKind.Utc);
        expiresAt = DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc);
        var shiftStart = VietnamTimeHelper.GetShiftStartUtc(shift!);
        if (offeredAt > DateTime.MaxValue.Subtract(ResponsePeriod) || offeredAt >= shiftStart || expiresAt <= offeredAt)
            return invalid;

        var twelveHourDeadline = offeredAt.Add(ResponsePeriod);
        var maximumDeadline = twelveHourDeadline < shiftStart ? twelveHourDeadline : shiftStart;
        // Do not silently extend/repair malformed legacy terms. A shorter stored deadline is respected.
        if (expiresAt > maximumDeadline) return invalid;

        var isExpired = application.Status == ApplicationStatus.OfferExpired ||
            application.Status == ApplicationStatus.Offered && nowUtc >= expiresAt;
        var canRespond = application.Status == ApplicationStatus.Offered && nowUtc >= offeredAt && nowUtc < expiresAt;
        return new(true, expiresAt, isExpired, canRespond);
    }
}
