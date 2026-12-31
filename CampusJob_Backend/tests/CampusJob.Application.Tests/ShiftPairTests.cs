using System.Reflection;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.ShiftPairs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

/// <summary>Ghép cặp ca (GĐ 5). "Bây giờ" là Thứ Hai 28/12/2026 08:00 giờ Việt Nam.</summary>
public sealed class ShiftPairTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 28, 1, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Tuesday = new(2026, 12, 29);

    private static JobApplication Slot(long id, int start, int end, ApplicationStatus status = ApplicationStatus.Pending,
        DateOnly? date = null, double lng = 105.80)
    {
        var job = NewJob(id, JobType.SpecificShift, lng);
        var slot = new JobTimeSlot { Id = id * 10, JobId = id, Job = job, WorkDate = date ?? Tuesday,
            StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end), Vacancies = 2 };
        var item = new JobApplication { Id = id, JobId = id, Job = job, JobSeekerId = "seeker",
            JobTimeSlot = slot, JobTimeSlotId = slot.Id };
        if (status == ApplicationStatus.Offered)
        {
            item.OfferedAtUtc = NowUtc.AddHours(-1);
            item.OfferExpiresAtUtc = NowUtc.AddHours(11);
        }
        item.MoveToTestStatus(status);
        return item;
    }

    private static Job NewJob(long id, JobType type, double lng) => new()
    {
        Id = id, Title = $"Việc {id}", JobType = type,
        Location = new NetTopologySuite.Geometries.Point(lng, 21.03) { SRID = 4326 }
    };

    private static CreateShiftPairRequest Pair(long first = 1, long second = 2, int rest = 15,
        DateTime? firstLeave = null, DateTime? secondLeave = null) => new(first, second, rest, firstLeave, secondLeave);

    [Fact]
    public async Task APairIsStoredOnceAndKeepsOnlyUsableLeaveTimes()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17, ApplicationStatus.Offered));
        var request = Pair(firstLeave: new DateTime(2026, 12, 28, 12, 0, 0), secondLeave: new DateTime(2026, 12, 29, 12, 20, 0));

        var created = (await world.Create().HandleAsync(request)).Value;
        var again = (await world.Create().HandleAsync(request)).Value;

        Assert.Equal(created.PairId, again.PairId);
        var pair = Assert.Single(world.Pairs.Rows);
        Assert.Null(pair.PrimaryLeaveAtUtc); // Sớm hơn 12 giờ trước buổi đầu.
        Assert.Equal(new DateTime(2026, 12, 29, 5, 20, 0, DateTimeKind.Utc), pair.SecondaryLeaveAtUtc);
        Assert.Equal((ApplicationStatus.Pending, ApplicationStatus.Offered), (world.Apps[0].Status, world.Apps[1].Status));
    }

    [Theory]
    [InlineData(11, 15, ApplicationStatus.Pending, 0)] // chồng giờ
    [InlineData(5, 7, ApplicationStatus.Pending, 0)] // ca 2 đứng trước ca 1
    [InlineData(13, 17, ApplicationStatus.Pending, 1)] // khác ngày
    [InlineData(13, 17, ApplicationStatus.Rejected, 0)]
    public async Task ShiftsThatCannotFollowEachOtherAreNotPaired(int start, int end, ApplicationStatus status, int dayOffset)
    {
        var world = new World(Slot(1, 8, 12), Slot(2, start, end, status, Tuesday.AddDays(dayOffset)));

        var error = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair()));

        Assert.Equal(ErrorCode.ShiftPairInvalid, error.ErrorCode);
        Assert.Empty(world.Pairs.Rows);
    }

    [Fact]
    public async Task AThirdConfirmedShiftOnTheSameDayBlocksThePair()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17), Slot(3, 18, 21, ApplicationStatus.Confirmed));
        var error = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair()));
        Assert.Equal(ErrorCode.ShiftPairInvalid, error.ErrorCode);
    }

    [Fact]
    public async Task BadInputAndForeignApplicationsAreRejected()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17), Slot(3, 6, 7, ApplicationStatus.Withdrawn));

        await Assert.ThrowsAsync<ValidationException>(() => world.Create().HandleAsync(Pair(rest: 10)));
        await Assert.ThrowsAsync<ValidationException>(() => world.Create().HandleAsync(Pair(2, 2)));
        var foreign = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair(99, 2)));
        Assert.Equal(ErrorCode.ApplicationNotFound, foreign.ErrorCode);
        var missing = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair(1, 99)));
        Assert.Equal(ErrorCode.ApplicationNotFound, missing.ErrorCode);
        var closed = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair(3, 2)));
        Assert.Equal(ErrorCode.ShiftPairInvalid, closed.ErrorCode);
    }

    [Fact]
    public async Task ASecondShiftBelongsToOnePairOnly()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17), Slot(3, 6, 7));
        await world.Create().HandleAsync(Pair(1, 2));

        var error = await Assert.ThrowsAsync<AppException>(() => world.Create().HandleAsync(Pair(3, 2)));

        Assert.Equal(ErrorCode.ShiftPairSecondaryTaken, error.ErrorCode);
    }

    [Fact]
    public async Task RemovingAPairLeavesBothApplicationsAlone()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17));
        await world.Create().HandleAsync(Pair());
        world.Pairs.Rows.Add(new ShiftPair { Id = 50, JobSeekerId = "someone-else" });

        var foreign = await Assert.ThrowsAsync<AppException>(() => world.Delete().HandleAsync(50));
        await world.Delete().HandleAsync(1);

        Assert.Equal(ErrorCode.ShiftPairNotFound, foreign.ErrorCode);
        Assert.Equal(50, Assert.Single(world.Pairs.Rows).Id);
        Assert.All(world.Apps, app => Assert.Equal(ApplicationStatus.Pending, app.Status));
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Offered, "SECOND_OFFER_FIRST_PENDING")]
    [InlineData(ApplicationStatus.Offered, ApplicationStatus.Pending, "FIRST_OFFER_SECOND_PENDING")]
    [InlineData(ApplicationStatus.Offered, ApplicationStatus.Offered, "BOTH_OFFERED")]
    [InlineData(ApplicationStatus.Confirmed, ApplicationStatus.Offered, "FIRST_CONFIRMED")]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Confirmed, "SECOND_CONFIRMED")]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Confirmed, "FIRST_ENDED")]
    [InlineData(ApplicationStatus.OfferExpired, ApplicationStatus.Pending, "FIRST_ENDED")]
    [InlineData(ApplicationStatus.Confirmed, ApplicationStatus.Declined, "SECOND_ENDED")]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Withdrawn, "SECOND_ENDED")]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Pending, "BOTH_PENDING")]
    public void TheSituationFollowsBothStatuses(ApplicationStatus first, ApplicationStatus second, string expected) =>
        Assert.Equal(expected, ShiftPairRules.Situation(first, second));

    [Theory]
    [InlineData(25, true)]
    [InlineData(75, false)]
    public async Task TheOfferContextTellsTheRoleAndWhetherTheGapIsEnough(int travel, bool fits)
    {
        var world = new World(Slot(1, 8, 12, lng: 105.70), Slot(2, 13, 17, ApplicationStatus.Offered)) { TravelMinutes = travel };
        await world.Create().HandleAsync(Pair(secondLeave: new DateTime(2026, 12, 29, 12, 20, 0)));

        var context = (await world.Context().HandleAsync(2)).Value;
        var item = Assert.Single(context.Pairs);

        Assert.Equal(("SECONDARY", "SECOND_OFFER_FIRST_PENDING", 1L, "PENDING"),
            (context.Role, item.Situation, item.OtherApplicationId, item.OtherStatus));
        Assert.Equal((travel, (bool?)fits), (item.TravelMin, item.TravelFits));
        Assert.Equal("PRIMARY", (await world.Context().HandleAsync(1)).Value.Role);
    }

    [Fact]
    public async Task AnUnpairedOfferHasNoContextAndAForeignOneIsNotFound()
    {
        var world = new World(Slot(1, 8, 12));

        var context = (await world.Context().HandleAsync(1)).Value;
        var error = await Assert.ThrowsAsync<AppException>(() => world.Context().HandleAsync(9));

        Assert.Equal(("NONE", 0), (context.Role, context.Pairs.Count));
        Assert.Equal(ErrorCode.ApplicationNotFound, error.ErrorCode);
    }

    [Fact]
    public async Task TurningTheReminderOnKeepsTheSavedLeaveTime()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17, ApplicationStatus.Offered));
        await world.Create().HandleAsync(Pair(secondLeave: new DateTime(2026, 12, 29, 12, 20, 0)));

        var saved = (await world.Reminder().HandleAsync(2, new PairReminderRequest(true))).Value;
        var wrong = await Assert.ThrowsAsync<AppException>(() => world.Reminder().HandleAsync(1, new PairReminderRequest(true)));

        Assert.True(saved.Enabled);
        Assert.Equal(new DateTime(2026, 12, 29, 5, 20, 0, DateTimeKind.Utc), saved.LeaveAtUtc);
        Assert.Equal(ErrorCode.ShiftPairNotFound, wrong.ErrorCode);
    }

    [Theory]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Pending, "PAIR_PRIMARY_ENDED:1", "Bạn muốn giữ hay bỏ", "applicationId=2")]
    [InlineData(ApplicationStatus.OfferExpired, ApplicationStatus.Offered, "PAIR_PRIMARY_ENDED:1", "Bạn muốn giữ hay bỏ", "tab=offers&applicationId=2")]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Confirmed, "PAIR_PRIMARY_ENDED:1", "vẫn còn hiệu lực", "applicationId=2")]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.CancelledConflict, "PAIR_SECONDARY_ENDED:1", "không thay đổi", "journeyJob=1&journeyShift=slot:10")]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Declined, null, null, null)]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Rejected, null, null, null)]
    public async Task AFailedShiftIsReportedOnce(ApplicationStatus first, ApplicationStatus second,
        string? key, string? text, string? link)
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17));
        world.Pairs.Rows.Add(new ShiftPair { Id = 1, JobSeekerId = "seeker", PrimaryApplicationId = 1,
            SecondaryApplicationId = 2, SecondaryLeaveAtUtc = NowUtc });
        world.Apps[0].MoveToTestStatus(first);
        world.Apps[1].MoveToTestStatus(second);
        var row = new ShiftPairScanRow(1, "seeker", 2);

        await world.Outcome().HandleAsync(row);
        await world.Outcome().HandleAsync(row);

        if (key is null)
        {
            Assert.Empty(world.Sent);
            return;
        }
        var (notice, outbox) = Assert.Single(world.Sent);
        Assert.Equal((key, notice.NotificationType), (outbox.EventKey, outbox.EventType));
        Assert.Contains(text!, notice.Content);
        using var payload = System.Text.Json.JsonDocument.Parse(outbox.Payload);
        Assert.Contains(link!, payload.RootElement.GetProperty("targetUrl").GetString());
        if (ShiftPairRules.IsEnded(first)) Assert.Null(world.Pairs.Rows[0].SecondaryLeaveAtUtc);
    }

    [Fact]
    public async Task AScheduleClashIsReportedAgainOnlyWhenItChanges()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17));
        world.Pairs.Rows.Add(new ShiftPair { Id = 1, JobSeekerId = "seeker", PrimaryApplicationId = 1, SecondaryApplicationId = 2,
            CreatedAtUtc = NowUtc });
        var row = new ShiftPairScanRow(1, "seeker", 2);

        await world.Conflict().HandleAsync(row);
        Assert.Empty(world.Sent);

        var tuesday = new JobSeekerSchedule { JobSeekerId = "seeker", DayOfWeek = ScheduleDay.Tuesday };
        tuesday.JobSeekerBusySlots.Add(new JobSeekerBusySlot { TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(10) } });
        world.Weekly.Add(tuesday);
        await world.Conflict().HandleAsync(row);
        await world.Conflict().HandleAsync(row);
        var first = Assert.Single(world.Sent);
        Assert.Equal("Lịch của bạn trùng với 'Việc 1' vào 29/12. Hệ thống không tự hủy ca nào.", first.Notice.Content);

        world.Busy.Add(new JobSeekerSpecificBusyDate { JobSeekerId = "seeker", BusyDate = Tuesday,
            TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(14), EndTime = TimeSpan.FromHours(15) } });
        await world.Conflict().HandleAsync(row);
        Assert.Equal(2, world.Sent.Count);
        Assert.Contains("'Việc 2' vào 29/12", world.Sent[1].Notice.Content);
        Assert.All(world.Apps, app => Assert.Equal(ApplicationStatus.Pending, app.Status));
    }

    [Fact]
    public async Task ADayGoingByDoesNotRepeatTheClashNotice()
    {
        var world = new World(Slot(1, 8, 12), Slot(2, 13, 17, date: Tuesday.AddDays(1)));
        world.Pairs.Rows.Add(new ShiftPair { Id = 1, JobSeekerId = "seeker", PrimaryApplicationId = 1,
            SecondaryApplicationId = 2, CreatedAtUtc = NowUtc });
        foreach (var (day, hour) in new[] { (ScheduleDay.Tuesday, 9), (ScheduleDay.Wednesday, 14) })
        {
            var schedule = new JobSeekerSchedule { JobSeekerId = "seeker", DayOfWeek = day };
            schedule.JobSeekerBusySlots.Add(new JobSeekerBusySlot { TimeSlot = new TimeSlot
                { StartTime = TimeSpan.FromHours(hour), EndTime = TimeSpan.FromHours(hour + 1) } });
            world.Weekly.Add(schedule);
        }
        var row = new ShiftPairScanRow(1, "seeker", 2);

        await world.Conflict().HandleAsync(row);
        world.Now = NowUtc.AddDays(1).AddHours(12); // 20:00 Thứ Ba, ca 1 đã qua.
        await world.Conflict().HandleAsync(row);

        Assert.Single(world.Sent);
    }

    [Fact]
    public async Task AnApplicationCanBeFirstInOnePairAndSecondInAnother()
    {
        var monday = Tuesday.AddDays(-1);
        var offered = Slot(2, 13, 17, ApplicationStatus.Offered, monday);
        offered.OfferExpiresAtUtc = NowUtc.AddHours(5); // đúng giờ bắt đầu ca
        var world = new World(Slot(1, 8, 12, date: monday), offered, Slot(3, 18, 21, date: monday));
        var leave = new DateTime(2026, 12, 28, 5, 20, 0); // đọc từ cơ sở dữ liệu nên không có múi giờ
        world.Pairs.Rows.Add(new ShiftPair { Id = 1, JobSeekerId = "seeker", PrimaryApplicationId = 1,
            SecondaryApplicationId = 2, SecondaryLeaveAtUtc = leave });

        var secondOnly = (await world.Context().HandleAsync(2)).Value;
        world.Pairs.Rows.Add(new ShiftPair { Id = 2, JobSeekerId = "seeker", PrimaryApplicationId = 2,
            SecondaryApplicationId = 3 });
        var both = (await world.Context().HandleAsync(2)).Value;

        Assert.Equal(DateTime.SpecifyKind(leave, DateTimeKind.Utc), secondOnly.EffectiveDeadlineUtc);
        Assert.Equal(DateTimeKind.Utc, Assert.Single(secondOnly.Pairs).LeaveAtUtc!.Value.Kind);
        Assert.Equal([false, true], both.Pairs.Select(x => x.IsPrimary));
        // Là ca 1 thì chỉ giờ xuất phát của ca 1 được thay hạn, giống lời nhắc.
        Assert.True(both.EffectiveDeadlineUtc > secondOnly.EffectiveDeadlineUtc);
        Assert.Equal(2, (await world.Context().HandleAsync(2)).Value.Pairs.Count);
    }

    // Lời mời gửi 09:00, hạn 18:00 (giờ trong bảng là giờ Việt Nam ngày 29/12).
    private static DateTime At(string time) =>
        DateTime.SpecifyKind(new DateTime(2026, 12, 29).Add(TimeSpan.Parse(time)).AddHours(-7), DateTimeKind.Utc);

    [Theory]
    [InlineData("17:25", "17:25")]
    [InlineData("08:00", "18:00")] // trước lúc gửi lời mời
    [InlineData("18:30", "18:00")] // sau hạn
    [InlineData(null, "18:00")]
    public void ALeaveTimeReplacesTheDeadlineOnlyInsideTheOfferWindow(string? leave, string expected) =>
        Assert.Equal(At(expected), OfferReminderPolicy.ResolveDeadline(At("09:00"), At("18:00"), leave is null ? null : At(leave)));

    [Theory]
    [InlineData("17:09", null)]
    [InlineData("17:10", OfferReminderMark.BeforeDeadline)]
    [InlineData("17:30", OfferReminderMark.BeforeDeadline)] // máy chủ tắt qua giờ đi vẫn gửi được
    [InlineData("18:00", null)]
    public void ReminderByLeaveTimeStopsOnlyWhenTheOfferExpires(string now, OfferReminderMark? expected) =>
        Assert.Equal(expected, OfferReminderPolicy.GetDue(At("09:00"), At("17:25"), At(now), At("18:00"))?.Mark);

    [Fact]
    public void TheRoleInThePairDecidesWhoIsReminded()
    {
        var leave = At("17:25");
        ReminderPair Secondary(ApplicationStatus first, bool enabled) => new(false, first, null, leave, enabled);

        Assert.Equal((true, (DateTime?)null), OfferReminderPolicy.ResolvePairing([]));
        Assert.Equal((true, (DateTime?)At("07:00")), OfferReminderPolicy.ResolvePairing(
            [new(true, ApplicationStatus.Offered, leave, null, false), new(true, ApplicationStatus.Offered, At("07:00"), null, false)]));
        Assert.Equal((false, (DateTime?)null), OfferReminderPolicy.ResolvePairing([Secondary(ApplicationStatus.Pending, false)]));
        Assert.Equal((true, (DateTime?)leave), OfferReminderPolicy.ResolvePairing([Secondary(ApplicationStatus.Pending, true)]));
        Assert.Equal((true, (DateTime?)null), OfferReminderPolicy.ResolvePairing([Secondary(ApplicationStatus.Rejected, false)]));
    }

    private sealed class Clock(DateTime? now = null) : IClock
    {
        public DateTime UtcNow => now ?? NowUtc;
    }

    private sealed class Seeker : ICurrentUser
    {
        public string? UserId => "seeker";
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => true;
    }

    private sealed class PairStore : IShiftPairRepository
    {
        public List<ShiftPair> Rows { get; } = [];

        public Task<ShiftPair?> GetBySecondaryAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows.SingleOrDefault(x => x.SecondaryApplicationId == id));
        public Task<ShiftPair?> GetOwnedAsync(long id, string owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows.SingleOrDefault(x => x.Id == id && x.JobSeekerId == owner));
        public Task<IReadOnlyList<ShiftPair>> GetByApplicationAsync(long id, string owner, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ShiftPair>>(Rows.Where(x => x.JobSeekerId == owner &&
                (x.PrimaryApplicationId == id || x.SecondaryApplicationId == id)).ToArray());
        public Task AddAsync(ShiftPair pair, CancellationToken cancellationToken = default)
        {
            pair.Id = Rows.Count + 1;
            Rows.Add(pair);
            return Task.CompletedTask;
        }
        public Task RemoveAsync(ShiftPair pair, CancellationToken cancellationToken = default)
        {
            Rows.Remove(pair);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<ShiftPairScanRow>> GetPendingOutcomesAsync(int size, long after, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<ShiftPairScanRow>> GetOpenPairsAsync(int size, long after, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    /// <summary>Chỉ trả lời những hàm được khai báo; hàm khác ném lỗi để lộ lời gọi ngoài dự kiến.</summary>
    public class Stub<T> : DispatchProxy where T : class
    {
        private Dictionary<string, Func<object?[], object?>> _answers = [];

        public static T Of(params (string Name, Func<object?[], object?> Answer)[] answers)
        {
            var proxy = Create<T, Stub<T>>();
            ((Stub<T>)(object)proxy)._answers = answers.ToDictionary(x => x.Name, x => x.Answer);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            _answers.TryGetValue(method!.Name, out var answer) ? answer(args!) : throw new NotSupportedException(method.Name);
    }

    private sealed class World(params JobApplication[] apps)
    {
        public JobApplication[] Apps { get; } = apps;
        public PairStore Pairs { get; } = new();
        public List<(Notification Notice, NotificationOutbox Outbox)> Sent { get; } = [];
        public List<JobSeekerSchedule> Weekly { get; } = [];
        public List<JobSeekerSpecificBusyDate> Busy { get; } = [];
        public int TravelMinutes { get; init; } = 20;
        public DateTime Now { get; set; } = NowUtc;

        private IApplicationRepository Repository => Stub<IApplicationRepository>.Of(
            (nameof(IApplicationRepository.GetSeekerOfferMutationSnapshotAsync), args => Task.FromResult(new OfferMutationSnapshot(
                Apps.Where(x => x.Id == (long)args[1]! || ShiftPairRules.IsOpen(x.Status)).ToArray(), [], []))),
            (nameof(IApplicationRepository.GetSeekerApplicationsAsync), _ => Task.FromResult<IReadOnlyList<JobApplication>>(Apps)),
            (nameof(IApplicationRepository.HasOutboxEventAsync), args => Task.FromResult(Sent.Any(x => x.Outbox.EventKey == (string)args[0]!))),
            (nameof(IApplicationRepository.AddNotificationWithOutboxAsync), args =>
            {
                Sent.Add(((Notification)args[0]!, (NotificationOutbox)args[1]!));
                return Task.CompletedTask;
            }));

        private static IUserRepository Users => Stub<IUserRepository>.Of(
            (nameof(IUserRepository.GetByIdWithRoleAsync), _ => Task.FromResult<User?>(new User { Id = "seeker", AccountStatus = AccountStatus.Active })));

        private static IUnitOfWork Work => Stub<IUnitOfWork>.Of(
            (nameof(IUnitOfWork.BeginReadCommittedTransactionAsync), _ => Task.CompletedTask),
            (nameof(IUnitOfWork.CommitTransactionAsync), _ => Task.CompletedTask),
            (nameof(IUnitOfWork.RollbackTransactionAsync), _ => Task.CompletedTask),
            (nameof(IUnitOfWork.SaveChangesAsync), _ => Task.FromResult(1)));

        private IJobSeekerRepository Seekers => Stub<IJobSeekerRepository>.Of(
            (nameof(IJobSeekerRepository.GetWeeklySchedulesWithSlotsAsync), _ => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Weekly)),
            (nameof(IJobSeekerRepository.GetUpComingSpecificBusyDateAsync), _ => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Busy)));

        private IRouteEstimateProvider Routes => Stub<IRouteEstimateProvider>.Of(
            (nameof(IRouteEstimateProvider.EstimateOneToManyAsync), _ => Task.FromResult<IReadOnlyList<RouteLegEstimate>>(
                [RouteLegEstimate.BaselineOk(TravelMinutes, 4000, "fake", NowUtc)])));

        public CreateShiftPairHandler Create() => new(Repository, Pairs, new Seeker(), Users, Work, new Clock(),
            NullLogger<CreateShiftPairHandler>.Instance);
        public DeleteShiftPairHandler Delete() => new(Pairs, new Seeker(), Users, Work);
        public SetPairReminderHandler Reminder() => new(Repository, Pairs, new Seeker(), Users, Work, new Clock());
        public GetOfferPairContextHandler Context() => new(Repository, Pairs, Routes, new Seeker(), Users, new Clock(),
            NullLogger<GetOfferPairContextHandler>.Instance);
        public NotifyPairOutcomeHandler Outcome() => new(Repository, Pairs, Work, new Clock(),
            NullLogger<NotifyPairOutcomeHandler>.Instance);
        public CheckPairScheduleConflictHandler Conflict() => new(Repository, Pairs, Seekers, Work, new Clock(Now),
            NullLogger<CheckPairScheduleConflictHandler>.Instance);
    }
}
