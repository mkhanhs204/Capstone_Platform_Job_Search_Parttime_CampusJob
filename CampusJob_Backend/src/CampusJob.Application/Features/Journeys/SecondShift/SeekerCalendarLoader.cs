using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Journeys.SecondShift;

internal static class SeekerCalendarLoader
{
    /// <summary>Ứng viên đang đăng nhập và còn hoạt động mới được đối chiếu lịch; còn lại xem như khách.</summary>
    public static async Task<SeekerCalendar?> LoadAsync(
        ICurrentUser currentUser,
        IUserRepository users,
        IApplicationRepository applications,
        IJobSeekerRepository seekers,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        if (await ActiveSeekerIdAsync(currentUser, users, cancellationToken) is not { } userId) return null;

        // Lần lượt vì các repository dùng chung một DbContext.
        var rows = await applications.GetSeekerApplicationsAsync(userId, cancellationToken);
        var weekly = await seekers.GetWeeklySchedulesWithSlotsAsync(userId, cancellationToken);
        var specific = await seekers.GetUpComingSpecificBusyDateAsync(userId, from.AddDays(-1), cancellationToken);
        return new SeekerCalendar(rows, weekly, specific);
    }

    /// <summary>Id của ứng viên đang đăng nhập và còn hoạt động; không phải thì null.</summary>
    public static async Task<string?> ActiveSeekerIdAsync(
        ICurrentUser currentUser, IUserRepository users, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId)) return null;
        var user = await users.GetByIdWithRoleAsync(userId, cancellationToken);
        return user is not null && user.AccountStatus == AccountStatus.Active &&
            string.Equals(user.Role?.Name, "JOBSEEKER", StringComparison.OrdinalIgnoreCase) ? userId : null;
    }
}
