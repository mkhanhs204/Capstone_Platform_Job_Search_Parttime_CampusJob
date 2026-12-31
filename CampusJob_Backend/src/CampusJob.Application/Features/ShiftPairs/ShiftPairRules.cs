using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Luật ghép cặp ca (BR-JNY-23 đến 30). Hàm thuần, không đọc dữ liệu.</summary>
public static class ShiftPairRules
{
    /// <summary>Giờ xuất phát chỉ nhận khi nằm trong khoảng này trước buổi đầu tiên của ca.</summary>
    public static readonly TimeSpan LeaveWindow = TimeSpan.FromHours(12);

    public const string SituationFirstEnded = "FIRST_ENDED";
    public const string SituationSecondEnded = "SECOND_ENDED";
    public const string SituationFirstConfirmed = "FIRST_CONFIRMED";
    public const string SituationSecondConfirmed = "SECOND_CONFIRMED";
    public const string SituationBothOffered = "BOTH_OFFERED";
    public const string SituationSecondOfferFirstPending = "SECOND_OFFER_FIRST_PENDING";
    public const string SituationFirstOfferSecondPending = "FIRST_OFFER_SECOND_PENDING";
    public const string SituationBothPending = "BOTH_PENDING";

    public static bool IsOpen(ApplicationStatus status) =>
        status is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed;

    /// <summary>Ca không thành: bị từ chối, hết hạn, rút đơn hoặc hủy do trùng.</summary>
    public static bool IsEnded(ApplicationStatus status) => status is ApplicationStatus.Rejected or
        ApplicationStatus.OfferExpired or ApplicationStatus.Withdrawn or ApplicationStatus.Declined or
        ApplicationStatus.CancelledConflict;

    public static string StatusText(ApplicationStatus status) => status switch
    {
        ApplicationStatus.OfferExpired => "OFFER_EXPIRED",
        ApplicationStatus.CancelledConflict => "CANCELLED_CONFLICT",
        ApplicationStatus.NoShow => "NO_SHOW",
        _ => status.ToString().ToUpperInvariant()
    };

    /// <summary>
    /// Có ít nhất một buổi chung, ca 2 bắt đầu sau khi ca 1 tan ở mọi buổi chung,
    /// và không ngày nào của ca 2 quá hai ca tính cả các ca đã xác nhận khác.
    /// </summary>
    public static bool CanPair(JobApplication first, JobApplication second, IReadOnlyList<JobApplication> own, DateOnly today)
    {
        if (!IsShift(first) || !IsShift(second)) return false;

        var others = new SeekerCalendar(own.Where(x => x.Id != first.Id && x.Id != second.Id).ToArray(), [], []);
        var shared = false;
        foreach (var date in WeeklyPairPlanner.Occurrences(second, today))
        {
            var hasFirst = WeeklyPairPlanner.Runs(first, date);
            if (hasFirst)
            {
                shared = true;
                if (!SecondShiftRules.IsAfterFirst(
                        WeeklyPairPlanner.OccurrenceOn(first, date), WeeklyPairPlanner.OccurrenceOn(second, date)))
                    return false;
            }

            if (others.ConfirmedShiftsOn(date, null) + (hasFirst ? 1 : 0) >= SecondShiftRules.MaxShiftsPerDay)
                return false;
        }

        return shared;
    }

    public static DateTime? FirstSessionStartUtc(JobApplication shift)
    {
        if (!IsShift(shift)) return null;
        var date = WeeklyPairPlanner.Occurrences(shift, DateOnly.MinValue).Cast<DateOnly?>().FirstOrDefault();
        if (date is not { } first) return null;
        var start = shift.JobTimeSlot?.StartTime ?? shift.JobRecurringShift!.StartTime;
        return VietnamTimeHelper.GetShiftStartUtc(first, start);
    }

    /// <summary>Giờ xuất phát theo giờ Việt Nam đổi sang UTC; ngoài 12 giờ trước buổi đầu thì bỏ.</summary>
    public static DateTime? LeaveToUtc(JobApplication shift, DateTime? leaveAtLocal)
    {
        if (leaveAtLocal is not { } local || FirstSessionStartUtc(shift) is not { } start) return null;
        var utc = VietnamTimeHelper.GetShiftStartUtc(DateOnly.FromDateTime(local), local.TimeOfDay);
        return utc <= start && utc >= start - LeaveWindow ? utc : null;
    }

    /// <summary>Thứ tự xét quan trọng: ca không thành trước, rồi đã xác nhận, rồi lời mời.</summary>
    public static string Situation(ApplicationStatus first, ApplicationStatus second)
    {
        if (IsEnded(first) && !IsEnded(second)) return SituationFirstEnded;
        if (IsEnded(second)) return SituationSecondEnded;
        if (!IsUnconfirmed(first)) return SituationFirstConfirmed;
        if (!IsUnconfirmed(second)) return SituationSecondConfirmed;
        return (first, second) switch
        {
            (ApplicationStatus.Offered, ApplicationStatus.Offered) => SituationBothOffered,
            (_, ApplicationStatus.Offered) => SituationSecondOfferFirstPending,
            (ApplicationStatus.Offered, _) => SituationFirstOfferSecondPending,
            _ => SituationBothPending
        };
    }

    private static bool IsUnconfirmed(ApplicationStatus status) =>
        status is ApplicationStatus.Pending or ApplicationStatus.Offered;

    private static bool IsShift(JobApplication shift) => ApplicationWorkSchedule.GetJobType(shift) switch
    {
        JobType.SpecificShift => shift.JobTimeSlot is not null,
        JobType.RecurringParttime => shift.JobRecurringShift is not null,
        _ => false
    };
}
