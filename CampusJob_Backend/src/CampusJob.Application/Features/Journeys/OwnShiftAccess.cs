using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Journeys;

/// <summary>
/// BR-JNY-51: người có đơn đang chờ, được mời hoặc đã xác nhận ở đúng ca đó vẫn xem được đường,
/// kể cả khi ca đã đủ người hoặc tin không còn công khai. Người khác nhận phản hồi như cũ.
/// </summary>
internal static class OwnShiftAccess
{
    /// <summary>
    /// <paramref name="listed"/> là tin đọc được theo đường công khai. Trả về tin được phép dùng (null nếu không)
    /// và cho biết người gọi đang giữ ca đó. Chỉ tra đơn khi tin không công khai hoặc ca đã hết chỗ.
    /// </summary>
    public static async Task<(Job? Job, bool Held)> ResolveAsync(
        IJobDiscoveryReadRepository discovery,
        ICurrentUser currentUser,
        IUserRepository users,
        IApplicationRepository applications,
        Job? listed,
        long jobId,
        string? shiftRef,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var visible = listed is not null && JobPublicationRules.IsPublic(listed, nowUtc) ? listed : null;
        if (visible is not null && !IsFull(visible, shiftRef, nowUtc)) return (visible, false);
        if (!await HoldsAsync(currentUser, users, applications, jobId, shiftRef, cancellationToken))
            return (visible, false);

        return (visible ?? await discovery.GetJobForApplicantJourneyAsync(jobId, cancellationToken), true);
    }

    private static bool IsFull(Job job, string? shiftRef, DateTime nowUtc) =>
        shiftRef is not null && JourneyShiftLookup.Find(job, shiftRef) is { } shift &&
        JobAvailability.Remaining(shift.Target, nowUtc) <= 0;

    private static async Task<bool> HoldsAsync(
        ICurrentUser currentUser,
        IUserRepository users,
        IApplicationRepository applications,
        long jobId,
        string? shiftRef,
        CancellationToken cancellationToken)
    {
        var slotId = JourneyRequestRules.TryParsePrefixedId(shiftRef, "slot:");
        var recurringId = JourneyRequestRules.TryParsePrefixedId(shiftRef, "recurring:");
        if (slotId is null && recurringId is null) return false;
        if (await SeekerCalendarLoader.ActiveSeekerIdAsync(currentUser, users, cancellationToken) is not { } seekerId)
            return false;

        var rows = await applications.GetSeekerApplicationsAsync(seekerId, cancellationToken);
        return rows.Any(row => row.JobId == jobId && row.JobTimeSlotId == slotId && row.JobRecurringShiftId == recurringId &&
            row.Status is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed);
    }
}
