using System.Security.Cryptography;
using System.Text.Json;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers;

public static class OfferImpactCalculator
{
    public static bool HasOfferEvidence(JobApplication item) => item.OfferedAtUtc.HasValue ||
        item.Status is ApplicationStatus.Offered or ApplicationStatus.Declined or ApplicationStatus.OfferExpired or ApplicationStatus.CancelledConflict ||
        item.ApplicationStatusHistories.Any(history => history.OldStatus == "OFFERED" || history.NewStatus == "OFFERED");

    // Existing recruiter callers retain the concrete-shift contract.
    public static bool Overlaps(JobApplication selected, JobApplication other) => other.Id != selected.Id &&
        other.JobSeekerId == selected.JobSeekerId && other.JobTimeSlot is not null && selected.JobTimeSlot is not null &&
        CampusJob.Domain.Rules.ShiftTimeRules.DoShiftsOverlap(selected.JobTimeSlot.WorkDate, selected.JobTimeSlot.StartTime,
            selected.JobTimeSlot.EndTime, other.JobTimeSlot.WorkDate, other.JobTimeSlot.StartTime, other.JobTimeSlot.EndTime);

    public static bool SeekerOverlaps(JobApplication selected, JobApplication other) => other.Id != selected.Id &&
        other.JobSeekerId == selected.JobSeekerId && ApplicationWorkSchedule.Overlaps(selected, other);

    public static OfferImpactDto Calculate(JobApplication selected, IReadOnlyList<JobApplication> candidates)
    {
        var rows = candidates.Where(other => SeekerOverlaps(selected, other) &&
            other.Status is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed)
            .OrderBy(other => other.Id).ToArray();
        var canonical = new
        {
            version = 2, selected.JobSeekerId, selected = Snapshot(selected),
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
        item.Id, item.JobId, item.JobTimeSlotId, item.JobRecurringShiftId, item.Status,
        jobType = ApplicationWorkSchedule.GetJobType(item),
        offeredAt = item.OfferedAtUtc?.Ticks, expiresAt = item.OfferExpiresAtUtc?.Ticks,
        date = item.JobTimeSlot?.WorkDate.DayNumber,
        start = item.JobTimeSlot?.StartTime.Ticks ?? item.JobRecurringShift?.StartTime.Ticks,
        end = item.JobTimeSlot?.EndTime.Ticks ?? item.JobRecurringShift?.EndTime.Ticks,
        recurringFrom = item.JobRecurringShift?.StartDate.DayNumber,
        recurringTo = item.JobRecurringShift?.EndDate.DayNumber,
        recurringDays = ApplicationWorkSchedule.GetRecurringDays(item),
        deadline = item.Job?.Deadline?.Ticks,
        recruitmentDeadline = item.Job?.ExpiredAtUtc?.Ticks
    };
    private static OfferConflictItemDto ToDto(JobApplication item, ApplicationStatus? result)
    {
        var window = ApplicationWorkSchedule.GetWindowUtc(item);
        var workDate = item.JobTimeSlot?.WorkDate ?? (window.HasValue
            ? DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(window.Value.StartUtc)) : default);
        return new(item.Id, item.JobId, item.JobTimeSlotId, item.Job?.Title ?? string.Empty,
            item.Job?.Recruiter?.CompanyName ?? string.Empty, workDate,
            item.JobTimeSlot?.StartTime ?? item.JobRecurringShift?.StartTime ?? default,
            item.JobTimeSlot?.EndTime ?? item.JobRecurringShift?.EndTime ?? default, item.Status, result)
        {
            JobType = ApplicationWorkSchedule.GetJobType(item),
            JobRecurringShiftId = item.JobRecurringShiftId,
            RecurringShiftName = item.JobRecurringShift?.ShiftName,
            RecurringDaysOfWeek = item.JobRecurringShift?.DaysOfWeek,
            RecurringStartDate = item.JobRecurringShift?.StartDate,
            RecurringEndDate = item.JobRecurringShift?.EndDate,
            WorkStartsAtUtc = window?.StartUtc,
            WorkEndsAtUtc = window?.EndUtc,
            Deadline = item.Job?.Deadline,
            IsRemote = item.Job?.IsRemote ?? false,
            SalaryType = item.Job?.SalaryType ?? CampusJob.Domain.Enums.SalaryType.Hourly
        };
    }
}
