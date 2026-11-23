using CampusJob.Application.Features.Applications;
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
        CampusJob.Domain.Rules.ShiftTimeRules.IsValidShift(shift.WorkDate, shift.StartTime, shift.EndTime);

    public static DateTime? GetMaximumDeadlineUtc(ApplicationEntity application, DateTime offeredAtUtc)
    {
        offeredAtUtc = DateTime.SpecifyKind(offeredAtUtc, DateTimeKind.Utc);
        if (offeredAtUtc > DateTime.MaxValue.Subtract(ResponsePeriod)) return null;
        var deadline = offeredAtUtc.Add(ResponsePeriod);
        if (ApplicationWorkSchedule.GetJobType(application) == JobType.ProjectDeadline)
        {
            if (application.JobTimeSlotId.HasValue || application.JobRecurringShiftId.HasValue ||
                application.JobTimeSlot is not null || application.JobRecurringShift is not null ||
                application.Job?.Deadline is not { } deliveryDeadline) return null;
            deliveryDeadline = DateTime.SpecifyKind(deliveryDeadline, DateTimeKind.Utc);
            if (deliveryDeadline < deadline) deadline = deliveryDeadline;
            if (application.Job.ExpiredAtUtc is { } recruitmentDeadline && recruitmentDeadline < deadline)
                deadline = DateTime.SpecifyKind(recruitmentDeadline, DateTimeKind.Utc);
        }
        else
        {
            var window = ApplicationWorkSchedule.GetWindowUtc(application);
            if (!window.HasValue) return null;
            if (window.Value.StartUtc < deadline) deadline = window.Value.StartUtc;
        }
        return deadline > offeredAtUtc ? deadline : null;
    }

    public static OfferResponseWindow Evaluate(ApplicationEntity application, DateTime nowUtc)
    {
        var invalid = new OfferResponseWindow(false, null, application.Status == ApplicationStatus.OfferExpired, false);
        if (application.OfferedAtUtc is not { } offeredAt || application.OfferExpiresAtUtc is not { } expiresAt)
            return invalid;

        // MySQL DATETIME may materialize as Unspecified. These columns store UTC, not local time.
        offeredAt = DateTime.SpecifyKind(offeredAt, DateTimeKind.Utc);
        expiresAt = DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc);
        var maximumDeadline = GetMaximumDeadlineUtc(application, offeredAt);
        if (!maximumDeadline.HasValue || expiresAt <= offeredAt)
            return invalid;
        // Do not silently extend/repair malformed legacy terms. A shorter stored deadline is respected.
        if (expiresAt > maximumDeadline.Value) return invalid;

        var isExpired = application.Status == ApplicationStatus.OfferExpired ||
            application.Status == ApplicationStatus.Offered && nowUtc >= expiresAt;
        var canRespond = application.Status == ApplicationStatus.Offered && nowUtc >= offeredAt && nowUtc < expiresAt;
        return new(true, expiresAt, isExpired, canRespond);
    }
}
