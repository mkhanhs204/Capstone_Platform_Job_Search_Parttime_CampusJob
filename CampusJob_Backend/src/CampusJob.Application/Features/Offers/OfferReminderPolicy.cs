using CampusJob.Application.Common.Time;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Offers;

public enum OfferReminderMark { BeforeDeadline, Evening }

public sealed record OfferReminder(OfferReminderMark Mark, DateTime DueAtUtc, DateTime DeadlineUtc);

/// <summary>Một cặp ca có đơn đang xét, dùng để quyết định có nhắc và nhắc theo giờ nào.</summary>
public sealed record ReminderPair(
    bool IsPrimary,
    ApplicationStatus PrimaryStatus,
    DateTime? PrimaryLeaveAtUtc,
    DateTime? SecondaryLeaveAtUtc,
    bool SecondaryReminderEnabled);

public static class OfferReminderPolicy
{
    public static readonly TimeSpan LeadTime = TimeSpan.FromMinutes(15);

    /// <summary>Khoảng xa nhất từ mốc nhắc đến hạn: 21:30 → 06:00.</summary>
    public static readonly TimeSpan MaximumLead = TimeSpan.FromMinutes(510);

    private static readonly TimeSpan EveningMark = new(21, 30, 0);
    private static readonly TimeSpan NightStartsAt = TimeSpan.FromHours(22);
    private static readonly TimeSpan NightEndsAt = TimeSpan.FromHours(6);

    /// <summary>Giờ xuất phát chỉ thay hạn lời mời khi nó nằm giữa lúc gửi lời mời và hạn đó.</summary>
    public static DateTime ResolveDeadline(DateTime offeredAtUtc, DateTime offerDeadlineUtc, DateTime? leaveAtUtc) =>
        leaveAtUtc is { } leave && leave > offeredAtUtc && leave < offerDeadlineUtc ? leave : offerDeadlineUtc;

    /// <summary>
    /// Đơn không thuộc cặp hoặc là ca 1 thì luôn nhắc. Đơn chỉ là ca 2 khi ca 1 còn mở thì chỉ nhắc khi ứng viên bật;
    /// ca 1 đã đóng thì đây là ca duy nhất nên lại luôn nhắc.
    /// </summary>
    public static (bool Remind, DateTime? LeaveAtUtc) ResolvePairing(IReadOnlyCollection<ReminderPair> pairs)
    {
        if (pairs.Count == 0) return (true, null);

        var primary = pairs.Where(x => x.IsPrimary).ToArray();
        if (primary.Length > 0) return (true, primary.Min(x => x.PrimaryLeaveAtUtc));

        var pair = pairs.First();
        var firstOpen = pair.PrimaryStatus is ApplicationStatus.Pending or ApplicationStatus.Offered
            or ApplicationStatus.Confirmed;
        if (!firstOpen) return (true, null);
        return pair.SecondaryReminderEnabled ? (true, pair.SecondaryLeaveAtUtc) : (false, null);
    }

    /// <summary>
    /// Mốc nhắc đang đến hạn gửi. Đã qua mốc 15 phút thì không bao giờ quay lại mốc buổi tối.
    /// Khi mốc tính theo giờ xuất phát, chỉ ngừng nhắc lúc hạn lời mời đã qua.
    /// </summary>
    public static OfferReminder? GetDue(DateTime offeredAtUtc, DateTime deadlineUtc, DateTime nowUtc,
        DateTime? offerDeadlineUtc = null)
    {
        if (nowUtc >= (offerDeadlineUtc ?? deadlineUtc))
            return null;

        var beforeDeadline = deadlineUtc - LeadTime;
        if (nowUtc >= beforeDeadline)
        {
            return offeredAtUtc <= beforeDeadline
                ? new OfferReminder(OfferReminderMark.BeforeDeadline, beforeDeadline, deadlineUtc)
                : null;
        }

        var evening = GetEveningMarkUtc(deadlineUtc);
        return evening is { } mark && nowUtc >= mark && offeredAtUtc < mark
            ? new OfferReminder(OfferReminderMark.Evening, mark, deadlineUtc)
            : null;
    }

    public static string BuildEventKey(long applicationId, OfferReminder reminder) =>
        $"OFFER_REMINDER:{applicationId}:{reminder.DeadlineUtc:yyyyMMddHHmm}:" +
        (reminder.Mark == OfferReminderMark.Evening ? "EVENING" : "T15");

    private static DateTime? GetEveningMarkUtc(DateTime deadlineUtc)
    {
        var local = VietnamTimeHelper.ToVietnamTime(deadlineUtc);
        DateTime eveningLocal;
        if (local.TimeOfDay >= NightStartsAt)
            eveningLocal = local.Date + EveningMark;
        else if (local.TimeOfDay <= NightEndsAt)
            eveningLocal = local.Date.AddDays(-1) + EveningMark;
        else
            return null;

        return DateTime.SpecifyKind(deadlineUtc - (local - eveningLocal), DateTimeKind.Utc);
    }
}
