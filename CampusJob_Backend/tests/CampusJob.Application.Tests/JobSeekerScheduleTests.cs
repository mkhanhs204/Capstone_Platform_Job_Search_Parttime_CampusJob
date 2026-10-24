using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Application.Features.Schedules.Queries.GetMySchedule;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class JobSeekerScheduleTests
{
    // =========================================================================
    // PHẦN 1: UNIT TESTS CHO XÁC THỰC & PROFILE JOBSEEKER (Authentication & Existence)
    // =========================================================================

    [Fact]
    public async Task GetMySchedule_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser(userId: null, isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyScheduleHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyScheduleQuery()));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, repo.ExistsCallsCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetMySchedule_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string? invalidUserId)
    {
        var currentUser = new FakeCurrentUser(userId: invalidUserId, isAuthenticated: true);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyScheduleHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyScheduleQuery()));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, repo.ExistsCallsCount);
    }

    [Fact]
    public async Task GetMySchedule_ShouldThrowAppException_WhenJobSeekerDoesNotExist()
    {
        const string missingUserId = "js-not-found";
        var currentUser = new FakeCurrentUser(missingUserId);
        var repo = new FakeJobSeekerRepository { JobSeekerExists = false };
        var handler = new GetMyScheduleHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyScheduleQuery()));

        Assert.Equal(ErrorCode.JobSeekerNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(1, repo.ExistsCallsCount);
        Assert.Equal(0, repo.GetGridSlotsCallsCount);
        Assert.Equal(0, repo.GetWeeklyCallsCount);
        Assert.Equal(0, repo.GetSpecificDatesCallsCount);
    }

    // =========================================================================
    // PHẦN 2: UNIT TESTS CHO LƯỚI KHUNG GIỜ 60 PHÚT (AvailableGridSlots)
    // =========================================================================

    [Fact]
    public async Task GetMySchedule_ShouldReturnEmptyGridSlots_WhenNoTimeSlotsInSystem()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository(); // Mặc định không nạp grid slots
        var handler = new GetMyScheduleHandler(currentUser, repo);

        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.AvailableGridSlots);
    }

    [Fact]
    public async Task GetMySchedule_ShouldMapAll17HourlyGridSlots_WithFormattedTime_WhenConfigured()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();
        repo.SeedStandard17HourlyGridSlots();

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(17, result.Value.AvailableGridSlots.Count);

        // Kiểm tra slot đầu tiên: 06:00 - 07:00
        var firstSlot = result.Value.AvailableGridSlots[0];
        Assert.Equal(1, firstSlot.TimeSlotId);
        Assert.Equal("06:00", firstSlot.StartTime);
        Assert.Equal("07:00", firstSlot.EndTime);

        // Kiểm tra slot cuối cùng: 22:00 - 23:00
        var lastSlot = result.Value.AvailableGridSlots[16];
        Assert.Equal(17, lastSlot.TimeSlotId);
        Assert.Equal("22:00", lastSlot.StartTime);
        Assert.Equal("23:00", lastSlot.EndTime);

        // Kiểm tra tất cả các slot đều định dạng chuẩn hh:mm (5 ký tự, có dấu hai chấm)
        foreach (var slot in result.Value.AvailableGridSlots)
        {
            Assert.Matches(@"^\d{2}:\d{2}$", slot.StartTime);
            Assert.Matches(@"^\d{2}:\d{2}$", slot.EndTime);
        }
    }

    // =========================================================================
    // PHẦN 3: UNIT TESTS CHO LỊCH BẬN HÀNG TUẦN (WeeklySchedule - 7 Ngày MONDAY -> SUNDAY)
    // =========================================================================

    [Fact]
    public async Task GetMySchedule_ShouldReturnAll7DaysWithEmptyBusySlots_WhenJobSeekerHasNoWeeklyScheduleSaved()
    {
        const string userId = "js-newbie";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyScheduleHandler(currentUser, repo);

        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.WeeklySchedule.Count);

        var expectedDays = new[]
        {
            "MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY", "SUNDAY"
        };

        var actualDays = result.Value.WeeklySchedule.Select(d => d.DayOfWeek).ToArray();
        Assert.Equal(expectedDays, actualDays);

        // Tất cả 7 ngày đều phải có BusySlots là rỗng
        foreach (var day in result.Value.WeeklySchedule)
        {
            Assert.Empty(day.BusySlots);
        }
    }

    [Fact]
    public async Task GetMySchedule_ShouldMapWeeklyBusySlotsForConfiguredDays_AndKeepOtherDaysEmpty()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var slotMorning = new TimeSlot { Id = 2, StartTime = TimeSpan.FromHours(7), EndTime = TimeSpan.FromHours(8) };
        var slotAfternoon = new TimeSlot { Id = 8, StartTime = TimeSpan.FromHours(13), EndTime = TimeSpan.FromHours(14) };

        // Cấu hình Thứ Hai bận 2 ô (07:00-08:00, 13:00-14:00) và Thứ Sáu bận 1 ô (13:00-14:00)
        repo.WeeklySchedules.Add(new JobSeekerSchedule
        {
            Id = 101,
            JobSeekerId = userId,
            DayOfWeek = ScheduleDay.Monday,
            JobSeekerBusySlots =
            [
                new JobSeekerBusySlot { ScheduleId = 101, TimeSlotId = slotMorning.Id, TimeSlot = slotMorning },
                new JobSeekerBusySlot { ScheduleId = 101, TimeSlotId = slotAfternoon.Id, TimeSlot = slotAfternoon }
            ]
        });

        repo.WeeklySchedules.Add(new JobSeekerSchedule
        {
            Id = 102,
            JobSeekerId = userId,
            DayOfWeek = ScheduleDay.Friday,
            JobSeekerBusySlots =
            [
                new JobSeekerBusySlot { ScheduleId = 102, TimeSlotId = slotAfternoon.Id, TimeSlot = slotAfternoon }
            ]
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.WeeklySchedule.Count);

        // Thứ Hai: 2 ô bận
        var monday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "MONDAY");
        Assert.Equal(2, monday.BusySlots.Count);
        Assert.Equal(2, monday.BusySlots[0].TimeSlotId);
        Assert.Equal("07:00", monday.BusySlots[0].StartTime);
        Assert.Equal("08:00", monday.BusySlots[0].EndTime);
        Assert.Equal(8, monday.BusySlots[1].TimeSlotId);
        Assert.Equal("13:00", monday.BusySlots[1].StartTime);
        Assert.Equal("14:00", monday.BusySlots[1].EndTime);

        // Thứ Sáu: 1 ô bận
        var friday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "FRIDAY");
        Assert.Single(friday.BusySlots);
        Assert.Equal(8, friday.BusySlots[0].TimeSlotId);

        // Các ngày còn lại: rỗng
        var tuesday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "TUESDAY");
        var sunday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "SUNDAY");
        Assert.Empty(tuesday.BusySlots);
        Assert.Empty(sunday.BusySlots);
    }

    [Fact]
    public async Task GetMySchedule_ShouldOrderBusySlotsByStartTimeAscending_WithinEachDay()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var slotEvening = new TimeSlot { Id = 13, StartTime = TimeSpan.FromHours(18), EndTime = TimeSpan.FromHours(19) };
        var slotMorning = new TimeSlot { Id = 2, StartTime = TimeSpan.FromHours(7), EndTime = TimeSpan.FromHours(8) };
        var slotNoon = new TimeSlot { Id = 7, StartTime = TimeSpan.FromHours(12), EndTime = TimeSpan.FromHours(13) };

        // Lưu vào DB theo thứ tự lộn xộn (Tối -> Sáng -> Trưa)
        repo.WeeklySchedules.Add(new JobSeekerSchedule
        {
            Id = 201,
            JobSeekerId = userId,
            DayOfWeek = ScheduleDay.Wednesday,
            JobSeekerBusySlots =
            [
                new JobSeekerBusySlot { ScheduleId = 201, TimeSlotId = slotEvening.Id, TimeSlot = slotEvening },
                new JobSeekerBusySlot { ScheduleId = 201, TimeSlotId = slotMorning.Id, TimeSlot = slotMorning },
                new JobSeekerBusySlot { ScheduleId = 201, TimeSlotId = slotNoon.Id, TimeSlot = slotNoon }
            ]
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        var wednesday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "WEDNESDAY");

        // Kết quả phải được sắp xếp theo thời gian tăng dần: Sáng (07:00) -> Trưa (12:00) -> Tối (18:00)
        Assert.Equal(3, wednesday.BusySlots.Count);
        Assert.Equal("07:00", wednesday.BusySlots[0].StartTime);
        Assert.Equal("12:00", wednesday.BusySlots[1].StartTime);
        Assert.Equal("18:00", wednesday.BusySlots[2].StartTime);
    }

    // =========================================================================
    // PHẦN 4: UNIT TESTS CHO LỊCH BẬN ĐỘT XUẤT (SpecificBusyDates)
    // =========================================================================

    [Fact]
    public async Task GetMySchedule_ShouldFilterUpcomingSpecificBusyDates_ByVietnamDate()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var slot = new TimeSlot { Id = 1, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) };

        // Ngày hôm qua (Quá khứ - phải bị lọc bỏ)
        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 1,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(-1),
            TimeSlotId = slot.Id,
            TimeSlot = slot,
            Note = "Đã diễn ra hôm qua"
        });

        // Ngày hôm nay (Hợp lệ - giữ lại)
        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 2,
            JobSeekerId = userId,
            BusyDate = todayVn,
            TimeSlotId = slot.Id,
            TimeSlot = slot,
            Note = "Bận hôm nay"
        });

        // Ngày mai (Hợp lệ - giữ lại)
        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 3,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(1),
            TimeSlotId = slot.Id,
            TimeSlot = slot,
            Note = "Thi cuối kỳ ngày mai"
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.SpecificBusyDates.Count);
        Assert.Equal(todayVn, repo.RequestedFromDate);

        // Chỉ chứa ngày hôm nay và ngày mai
        Assert.Contains(result.Value.SpecificBusyDates, d => d.Id == 2 && d.BusyDate == todayVn);
        Assert.Contains(result.Value.SpecificBusyDates, d => d.Id == 3 && d.BusyDate == todayVn.AddDays(1));
        Assert.DoesNotContain(result.Value.SpecificBusyDates, d => d.Id == 1);
    }

    [Fact]
    public async Task GetMySchedule_ShouldMapSpecificBusyDateDetails_IncludingTimeAndNotes()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var slotWithNote = new TimeSlot { Id = 10, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(11) };
        var slotWithoutNote = new TimeSlot { Id = 11, StartTime = TimeSpan.FromHours(14), EndTime = TimeSpan.FromHours(16) };

        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 100,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(2),
            TimeSlotId = slotWithNote.Id,
            TimeSlot = slotWithNote,
            Note = "Học bù môn Kiến trúc phần mềm"
        });

        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 101,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(3),
            TimeSlotId = slotWithoutNote.Id,
            TimeSlot = slotWithoutNote,
            Note = null // Không có ghi chú
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.SpecificBusyDates.Count);

        var firstDate = result.Value.SpecificBusyDates.Single(d => d.Id == 100);
        Assert.Equal(todayVn.AddDays(2), firstDate.BusyDate);
        Assert.Equal(10, firstDate.TimeSlotId);
        Assert.Equal("09:00", firstDate.StartTime);
        Assert.Equal("11:00", firstDate.EndTime);
        Assert.Equal("Học bù môn Kiến trúc phần mềm", firstDate.Note);

        var secondDate = result.Value.SpecificBusyDates.Single(d => d.Id == 101);
        Assert.Equal(todayVn.AddDays(3), secondDate.BusyDate);
        Assert.Equal(11, secondDate.TimeSlotId);
        Assert.Equal("14:00", secondDate.StartTime);
        Assert.Equal("16:00", secondDate.EndTime);
        Assert.Null(secondDate.Note);
    }

    [Fact]
    public async Task GetMySchedule_ShouldFormatNonHourlyTimeSlotsCorrectly_ForSpecificBusyDates()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        // Khung giờ lẻ phút (Ví dụ: 08:30 đến 11:45)
        var oddSlot = new TimeSlot
        {
            Id = 55,
            StartTime = new TimeSpan(8, 30, 0),
            EndTime = new TimeSpan(11, 45, 0)
        };

        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 500,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(4),
            TimeSlotId = oddSlot.Id,
            TimeSlot = oddSlot,
            Note = "Ca thi đột xuất lẻ phút"
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        var specificDate = result.Value.SpecificBusyDates.Single(d => d.Id == 500);
        Assert.Equal("08:30", specificDate.StartTime);
        Assert.Equal("11:45", specificDate.EndTime);
    }

    [Fact]
    public async Task GetMySchedule_ShouldReturnEmptySpecificDates_WhenStudentHasNoUpcomingBusyDates()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.SpecificBusyDates);
    }

    // =========================================================================
    // PHẦN 5: UNIT TESTS TỔNG THỂ DTO & CANCELLATION TOKEN
    // =========================================================================

    [Fact]
    public async Task GetMySchedule_ShouldReturnCompleteOverviewDto_WhenAllDataConfigured()
    {
        const string userId = "js-full-data";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();
        repo.SeedStandard17HourlyGridSlots();

        var slot1 = repo.HourlyGridSlots[1]; // 07:00-08:00
        var slot2 = repo.HourlyGridSlots[2]; // 08:00-09:00

        repo.WeeklySchedules.Add(new JobSeekerSchedule
        {
            Id = 1,
            JobSeekerId = userId,
            DayOfWeek = ScheduleDay.Monday,
            JobSeekerBusySlots =
            [
                new JobSeekerBusySlot { ScheduleId = 1, TimeSlotId = slot1.Id, TimeSlot = slot1 },
                new JobSeekerBusySlot { ScheduleId = 1, TimeSlotId = slot2.Id, TimeSlot = slot2 }
            ]
        });

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        repo.SpecificBusyDates.Add(new JobSeekerSpecificBusyDate
        {
            Id = 1,
            JobSeekerId = userId,
            BusyDate = todayVn.AddDays(1),
            TimeSlotId = slot1.Id,
            TimeSlot = slot1,
            Note = "Bận ca sáng mai"
        });

        var handler = new GetMyScheduleHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyScheduleQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(userId, result.Value.JobSeekerId);
        Assert.Equal(17, result.Value.AvailableGridSlots.Count);
        Assert.Equal(7, result.Value.WeeklySchedule.Count);
        Assert.Single(result.Value.SpecificBusyDates);

        var monday = result.Value.WeeklySchedule.Single(d => d.DayOfWeek == "MONDAY");
        Assert.Equal(2, monday.BusySlots.Count);
    }

    [Fact]
    public async Task GetMySchedule_ShouldPropagateCancellationToken_ToAllRepositoryCalls()
    {
        const string userId = "js-001";
        var currentUser = new FakeCurrentUser(userId);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyScheduleHandler(currentUser, repo);

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var result = await handler.HandleAsync(new GetMyScheduleQuery(), token);

        Assert.True(result.IsSuccess);
        Assert.Equal(token, repo.PassedCancellationToken);
    }

    // =========================================================================
    // FAKE TEST DOUBLES CHO CHẶNG 2
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated = true)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => "student@campusjob.vn";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public bool JobSeekerExists { get; set; } = true;
        public int ExistsCallsCount { get; private set; }
        public int GetGridSlotsCallsCount { get; private set; }
        public int GetWeeklyCallsCount { get; private set; }
        public int GetSpecificDatesCallsCount { get; private set; }

        public DateOnly? RequestedFromDate { get; private set; }
        public CancellationToken PassedCancellationToken { get; private set; }

        public List<TimeSlot> HourlyGridSlots { get; } = [];
        public List<JobSeekerSchedule> WeeklySchedules { get; } = [];
        public List<JobSeekerSpecificBusyDate> SpecificBusyDates { get; } = [];

        public void SeedStandard17HourlyGridSlots()
        {
            HourlyGridSlots.Clear();
            for (var hour = 6; hour <= 22; hour++)
            {
                HourlyGridSlots.Add(new TimeSlot
                {
                    Id = hour - 5,
                    StartTime = TimeSpan.FromHours(hour),
                    EndTime = TimeSpan.FromHours(hour + 1)
                });
            }
        }

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ExistsCallsCount++;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult(JobSeekerExists);
        }

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default)
        {
            GetGridSlotsCallsCount++;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<TimeSlot>>(HourlyGridSlots.ToList());
        }

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            GetWeeklyCallsCount++;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(
                WeeklySchedules.Where(s => s.JobSeekerId == jobSeekerId).ToList());
        }

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default)
        {
            GetSpecificDatesCallsCount++;
            RequestedFromDate = fromDate;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(
                SpecificBusyDates
                    .Where(d => d.JobSeekerId == jobSeekerId && d.BusyDate >= fromDate)
                    .OrderBy(d => d.BusyDate)
                    .ThenBy(d => d.TimeSlot.StartTime)
                    .ToList());
        }

        // --- Các phương thức IJobSeekerRepository khác (stubs) ---
        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeeker?>(null);

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeeker?>(null);

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerPreference?>(null);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeeekId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(Array.Empty<JobSeekerPreferredCategory>());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeSlot { Id = 1, StartTime = startTime, EndTime = endTime });

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerSpecificBusyDate?>(null);

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }
}
