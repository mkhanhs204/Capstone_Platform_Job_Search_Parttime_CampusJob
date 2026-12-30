using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Journeys;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Cho hộp thoại lời mời biết đơn này đang ghép với ca nào và ca đó ra sao. Chỉ đọc.</summary>
public class GetOfferPairContextHandler(
    IApplicationRepository applications,
    IShiftPairRepository pairs,
    IRouteEstimateProvider routes,
    ICurrentUser currentUser,
    IUserRepository users,
    IClock clock,
    ILogger<GetOfferPairContextHandler> logger)
{
    public const string RolePrimary = "PRIMARY";
    public const string RoleSecondary = "SECONDARY";
    public const string RoleNone = "NONE";

    public async Task<Result<OfferPairContextDto>> HandleAsync(long applicationId, CancellationToken cancellationToken = default)
    {
        var owner = await ShiftPairAccess.RequireSeekerAsync(currentUser, users, cancellationToken);
        var own = await applications.GetSeekerApplicationsAsync(owner, cancellationToken);
        var current = own.FirstOrDefault(x => x.Id == applicationId)
            ?? throw new AppException(ErrorCode.ApplicationNotFound);
        var found = await pairs.GetByApplicationAsync(applicationId, owner, cancellationToken);

        var now = clock.UtcNow;
        var role = found.Count == 0 ? RoleNone
            : found.Any(x => x.PrimaryApplicationId == applicationId) ? RolePrimary : RoleSecondary;
        var items = new List<OfferPairItemDto>(found.Count);

        foreach (var pair in found)
        {
            var first = own.FirstOrDefault(x => x.Id == pair.PrimaryApplicationId);
            var second = own.FirstOrDefault(x => x.Id == pair.SecondaryApplicationId);
            if (first is null || second is null) continue;

            var isPrimary = pair.PrimaryApplicationId == applicationId;
            var other = isPrimary ? second : first;
            var (travel, fits) = await TravelBetweenAsync(first, second, now, cancellationToken);
            items.Add(new OfferPairItemDto(
                pair.Id,
                ShiftPairRules.Situation(first.Status, second.Status),
                other.Id,
                other.Job.Title,
                other.Job.Recruiter?.CompanyName ?? string.Empty,
                ShiftPairRules.StatusText(other.Status),
                OfferDeadline(other, now),
                (isPrimary ? pair.PrimaryLeaveAtUtc : pair.SecondaryLeaveAtUtc) is { } leaveAt ? Utc(leaveAt) : null,
                pair.SecondaryReminderEnabled,
                pair.RestMinutes,
                travel,
                fits,
                isPrimary));
        }

        var deadline = OfferDeadline(current, now);
        if (deadline is { } offerDeadline)
        {
            // Cùng luật chọn giờ xuất phát với lời nhắc; ở đây không phụ thuộc việc có bật nhắc hay không.
            var leave = OfferReminderPolicy.ResolvePairing(found.Select(pair => new ReminderPair(
                pair.PrimaryApplicationId == applicationId,
                own.FirstOrDefault(x => x.Id == pair.PrimaryApplicationId)?.Status ?? ApplicationStatus.Withdrawn,
                pair.PrimaryLeaveAtUtc,
                pair.SecondaryLeaveAtUtc,
                SecondaryReminderEnabled: true)).ToArray()).LeaveAtUtc;
            deadline = OfferReminderPolicy.ResolveDeadline(Utc(current.OfferedAtUtc!.Value), offerDeadline,
                leave is { } value ? Utc(value) : null);
        }

        return Result<OfferPairContextDto>.Success(new(applicationId, role, deadline, items));
    }

    private static DateTime? OfferDeadline(JobApplication row, DateTime now) =>
        row.Status == ApplicationStatus.Offered ? OfferDeadlinePolicy.Evaluate(row, now).EffectiveDeadlineUtc : null;

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    /// <summary>Thời gian đi giữa hai chỗ làm, tính lại mỗi lần mở. Không cần tọa độ nhà; lỗi thì bỏ trống.</summary>
    private async Task<(int? Minutes, bool? Fits)> TravelBetweenAsync(
        JobApplication first, JobApplication second, DateTime now, CancellationToken cancellationToken)
    {
        if (first.Job.Location is not { } from || second.Job.Location is not { } to ||
            first.Job.IsRemote || second.Job.IsRemote)
            return (null, null);

        var today = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(now));
        var date = WeeklyPairPlanner.Occurrences(second, today)
            .Where(x => WeeklyPairPlanner.Runs(first, x))
            .Cast<DateOnly?>().FirstOrDefault();
        if (date is not { } shared) return (null, null);

        var end = WeeklyPairPlanner.OccurrenceOn(first, shared).EndLocal;
        var gap = (int)(WeeklyPairPlanner.OccurrenceOn(second, shared).StartLocal - end).TotalMinutes;
        var origin = new RoutePoint(from.Y, from.X);
        var destination = new RoutePoint(to.Y, to.X);
        if (JourneyShiftLookup.DistanceMeters(origin, destination) <= JourneyShiftLookup.SamePlaceMeters)
            return (0, gap >= 0);

        try
        {
            var departAt = new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Unspecified), TimeSpan.FromHours(7));
            var estimate = (await routes.EstimateOneToManyAsync(
                origin, [destination], RouteTravelMode.Moto, departAt, cancellationToken)).FirstOrDefault();
            return estimate is { Status: RouteLegStatus.Ok, DurationMin: { } minutes }
                ? (minutes, minutes <= gap)
                : (null, null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning("Không ước tính được đường giữa hai ca ({ErrorType}).", error.GetType().Name);
            return (null, null);
        }
    }
}
