using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Journeys;
using CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>
/// Báo khi lịch học hoặc ngày bận của ứng viên trùng với một ca trong cặp (BR-JNY-43).
/// Chỉ đọc lịch; không hủy ca nào.
/// </summary>
public class CheckPairScheduleConflictHandler(
    IApplicationRepository applications,
    IShiftPairRepository pairs,
    IJobSeekerRepository seekers,
    IUnitOfWork unitOfWork,
    IClock clock,
    ILogger<CheckPairScheduleConflictHandler> logger)
{
    public const string EventType = "PAIR_SCHEDULE_CONFLICT";
    private const int ListedDays = 5;

    public async Task<Result<bool>> HandleAsync(ShiftPairScanRow row, CancellationToken cancellationToken = default)
    {
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            await applications.GetSeekerOfferMutationSnapshotAsync(row.JobSeekerId, 0, cancellationToken);
            var own = await applications.GetSeekerApplicationsAsync(row.JobSeekerId, cancellationToken);
            var pair = await pairs.GetOwnedAsync(row.PairId, row.JobSeekerId, cancellationToken);
            var first = own.FirstOrDefault(x => x.Id == pair?.PrimaryApplicationId);
            var second = own.FirstOrDefault(x => x.Id == pair?.SecondaryApplicationId);
            if (pair is null || first is null || second is null ||
                !ShiftPairRules.IsOpen(first.Status) || !ShiftPairRules.IsOpen(second.Status))
                return await SkipAsync(cancellationToken);

            var now = clock.UtcNow;
            var localNow = VietnamTimeHelper.ToVietnamTime(now);
            // Xét từ ngày ghép cặp: dấu trùng không đổi chỉ vì một ngày bận đã trôi qua.
            var since = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(pair.CreatedAtUtc));
            var weekly = new SeekerCalendar([], await seekers.GetWeeklySchedulesWithSlotsAsync(row.JobSeekerId, cancellationToken), []);
            var specific = new SeekerCalendar([], [],
                await seekers.GetUpComingSpecificBusyDateAsync(row.JobSeekerId, since.AddDays(-1), cancellationToken));

            var tokens = new List<string>();
            var parts = new List<(JobApplication Application, string Text)>();
            foreach (var application in new[] { first, second })
            {
                var (keys, labels) = Conflicts(application, weekly, specific, since, localNow);
                tokens.AddRange(keys.Select(key => $"{application.Id}:{key}"));
                if (labels.Count == 0) continue;
                var listed = string.Join(", ", labels.Take(ListedDays));
                var more = labels.Count > ListedDays ? $" và {labels.Count - ListedDays} ngày khác" : string.Empty;
                parts.Add((application, $"'{application.Job.Title}' vào {listed}{more}"));
            }

            if (parts.Count == 0) return await SkipAsync(cancellationToken);

            var digest = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(string.Join("|", tokens.Order(StringComparer.Ordinal))))).ToLowerInvariant()[..16];
            var eventKey = $"{EventType}:{pair.Id}:{digest}";
            if (await applications.HasOutboxEventAsync(eventKey, cancellationToken)) return await SkipAsync(cancellationToken);

            var target = parts[0].Application;
            await applications.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = pair.JobSeekerId,
                NotificationType = EventType,
                Title = "Lịch của bạn trùng với ca làm",
                Content = $"Lịch của bạn trùng với {string.Join("; ", parts.Select(x => x.Text))}. Hệ thống không tự hủy ca nào.",
                CreatedAtUtc = now
            }, new NotificationOutbox
            {
                EventKey = eventKey,
                EventType = EventType,
                RecipientUserId = pair.JobSeekerId,
                ApplicationId = target.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = target.Id,
                    jobId = target.JobId,
                    targetUrl = ApplicationNotificationLinks.ApplicationDetail(target.Id)
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = now
            }, cancellationToken);

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<bool>.Success(true);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Shift pair schedule check rollback failed for pair {PairId}.", row.PairId); }
            throw;
        }
    }

    private async Task<Result<bool>> SkipAsync(CancellationToken cancellationToken)
    {
        await unitOfWork.RollbackTransactionAsync(cancellationToken);
        return Result<bool>.Success(false);
    }

    /// <summary>
    /// Dấu trùng tính từ ngày ghép cặp, nhãn chỉ gồm các buổi còn ở phía trước.
    /// Trùng lịch tuần của ca hằng tuần gộp theo thứ; còn lại ghi theo ngày.
    /// </summary>
    private static (IReadOnlyList<string> Keys, IReadOnlyList<string> Labels) Conflicts(
        JobApplication shift, SeekerCalendar weekly, SeekerCalendar specific, DateOnly since, DateTime localNow)
    {
        var recurring = ApplicationWorkSchedule.GetJobType(shift) == JobType.RecurringParttime;
        var weekdays = new SortedSet<int>();
        var dates = new SortedSet<DateOnly>();
        var upcomingWeekdays = new SortedSet<int>();
        var upcomingDates = new SortedSet<DateOnly>();

        foreach (var date in WeeklyPairPlanner.Occurrences(shift, since))
        {
            var session = WeeklyPairPlanner.OccurrenceOn(shift, date);
            var upcoming = session.StartLocal > localNow;

            bool Hits(SeekerCalendar calendar) => calendar.BusyBlocks(date)
                .Any(block => block.Start < session.EndLocal && block.End > session.StartLocal);

            var weeklyHit = Hits(weekly);
            if (weeklyHit && recurring)
            {
                weekdays.Add(JourneyShiftEvaluator.ToIsoDayOfWeek(date));
                if (upcoming) upcomingWeekdays.Add(JourneyShiftEvaluator.ToIsoDayOfWeek(date));
            }

            if ((weeklyHit && !recurring) || Hits(specific))
            {
                dates.Add(date);
                if (upcoming) upcomingDates.Add(date);
            }
        }

        var keys = weekdays.Select(day => $"W{day}").Concat(dates.Select(date => $"D{date:yyyyMMdd}")).ToArray();
        var labels = upcomingWeekdays.Select(SuggestSecondShiftHandler.DayLabel)
            .Concat(upcomingDates.Select(date => date.ToString("dd'/'MM", System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();
        return (keys, labels);
    }
}
