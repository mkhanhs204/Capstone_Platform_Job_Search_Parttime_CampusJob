using System.Security.Cryptography;
using System.Text.Json;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers;

public static class OfferImpactCalculator
{
    public static bool HasOfferEvidence(JobApplication item) => item.OfferedAtUtc.HasValue ||
        item.Status is ApplicationStatus.Offered or ApplicationStatus.Declined or ApplicationStatus.OfferExpired or ApplicationStatus.CancelledConflict ||
        item.ApplicationStatusHistories.Any(history => history.OldStatus == "OFFERED" || history.NewStatus == "OFFERED");

    public static bool Overlaps(JobApplication selected, JobApplication other) => other.Id != selected.Id &&
        other.JobSeekerId == selected.JobSeekerId && other.JobTimeSlot is not null && selected.JobTimeSlot is not null &&
        CampusJob.Domain.Rules.ShiftTimeRules.DoShiftsOverlap(selected.JobTimeSlot.WorkDate, selected.JobTimeSlot.StartTime,
            selected.JobTimeSlot.EndTime, other.JobTimeSlot.WorkDate, other.JobTimeSlot.StartTime, other.JobTimeSlot.EndTime);

    public static OfferImpactDto Calculate(JobApplication selected, IReadOnlyList<JobApplication> candidates)
    {
        var rows = candidates.Where(other => Overlaps(selected, other) &&
            other.Status is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed)
            .OrderBy(other => other.Id).ToArray();
        var canonical = new
        {
            version = 1, selected.JobSeekerId, selected = Snapshot(selected),
            others = rows.Select(Snapshot).ToArray()
        };
        // This is a concurrency version, not an authorization capability. Ownership is checked separately.
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical))).ToLowerInvariant();
        return new(hash, rows.Where(item => item.Status != ApplicationStatus.Confirmed).Select(item => ToDto(item,
                item.Status == ApplicationStatus.Pending ? ApplicationStatus.Withdrawn : ApplicationStatus.CancelledConflict)).ToArray(),
            rows.Where(item => item.Status == ApplicationStatus.Confirmed).Select(item => ToDto(item, null)).ToArray());
    }

    private static object Snapshot(JobApplication item) => new
    {
        item.Id, item.JobId, item.JobTimeSlotId, item.Status,
        offeredAt = item.OfferedAtUtc?.Ticks, expiresAt = item.OfferExpiresAtUtc?.Ticks,
        date = item.JobTimeSlot.WorkDate.DayNumber, start = item.JobTimeSlot.StartTime.Ticks, end = item.JobTimeSlot.EndTime.Ticks
    };
    private static OfferConflictItemDto ToDto(JobApplication item, ApplicationStatus? result) => new(item.Id, item.JobId,
        item.JobTimeSlotId, item.Job?.Title ?? string.Empty, item.Job?.Recruiter?.CompanyName ?? string.Empty,
        item.JobTimeSlot.WorkDate, item.JobTimeSlot.StartTime, item.JobTimeSlot.EndTime, item.Status, result);
}
