using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Schedules;
using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class JobSeekerSpecificBusyDateTests
{
    // =========================================================================
    // PHẦN 1: UNIT TESTS CHO JobSeekerScheduleRules.ValidateAddSpecificBusyDate
    // =========================================================================

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldSucceed_WhenAllInputsAreValid()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(3),
            StartTime = "08:30",
            EndTime = "11:15",
            Note = "Thi giữa kỳ môn Công nghệ phần mềm"
        };

        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today);

        Assert.Equal(new TimeSpan(8, 30, 0), startTime);
        Assert.Equal(new TimeSpan(11, 15, 0), endTime);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldSucceed_WhenNoteIsNull()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "14:00",
            EndTime = "17:00",
            Note = null
        };

        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today);

        Assert.Equal(new TimeSpan(14, 0, 0), startTime);
        Assert.Equal(new TimeSpan(17, 0, 0), endTime);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldSucceed_WhenNoteIsEmptyOrWhitespace()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(5),
            StartTime = "09:00",
            EndTime = "12:00",
            Note = "   "
        };

        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today);

        Assert.Equal(new TimeSpan(9, 0, 0), startTime);
        Assert.Equal(new TimeSpan(12, 0, 0), endTime);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldSucceed_WhenBusyDateIsToday()
    {
        // Biên: Ngày bận chính là hôm nay (vẫn được phép đăng ký)
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today,
            StartTime = "18:00",
            EndTime = "21:00",
            Note = "Bận ca tối"
        };

        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today);

        Assert.Equal(new TimeSpan(18, 0, 0), startTime);
        Assert.Equal(new TimeSpan(21, 0, 0), endTime);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldSucceed_WhenNoteIsExactlyMaxAllowedLength()
    {
        var today = new DateOnly(2026, 10, 22);
        var note255Chars = new string('A', JobSeekerScheduleRules.MaxNoteLength);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(2),
            StartTime = "07:00",
            EndTime = "09:00",
            Note = note255Chars
        };

        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today);

        Assert.Equal(new TimeSpan(7, 0, 0), startTime);
        Assert.Equal(new TimeSpan(9, 0, 0), endTime);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenCommandIsNull()
    {
        var today = new DateOnly(2026, 10, 22);

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(null!, today));

        Assert.True(ex.Errors.ContainsKey("Command"));
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenBusyDateIsInThePast()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(-1), // Ngày hôm qua
            StartTime = "08:00",
            EndTime = "10:00",
            Note = "Lịch quá khứ"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.BusyDate)));
        Assert.Contains("cannot be in the past", ex.Errors[nameof(AddSpecificBusyDateCommand.BusyDate)][0]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenStartTimeIsEmptyOrWhitespace(string? invalidStartTime)
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = invalidStartTime!,
            EndTime = "10:00"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.StartTime)));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("25:00")]
    [InlineData("12:60")]
    [InlineData("99:99")]
    [InlineData("10:00:00:00")]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenStartTimeHasInvalidFormat(string invalidStartTime)
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = invalidStartTime,
            EndTime = "12:00"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.StartTime)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenEndTimeIsEmptyOrWhitespace(string? invalidEndTime)
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "08:00",
            EndTime = invalidEndTime!
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
    }

    [Theory]
    [InlineData("xyz")]
    [InlineData("24:00")]
    [InlineData("15:61")]
    [InlineData("-01:00")]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenEndTimeHasInvalidFormat(string invalidEndTime)
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "08:00",
            EndTime = invalidEndTime
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenStartTimeEqualsEndTime()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "10:00",
            EndTime = "10:00"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
        Assert.Contains("strictly later than start time", ex.Errors[nameof(AddSpecificBusyDateCommand.EndTime)][0]);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenStartTimeIsLaterThanEndTime_CrossMidnight()
    {
        // Ca đêm vắt qua nửa đêm theo SDD IV.2.3 phải bị từ chối
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "22:00",
            EndTime = "06:00",
            Note = "Ca đêm qua ngày hôm sau"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
        Assert.Contains("Cross-midnight ranges are not supported", ex.Errors[nameof(AddSpecificBusyDateCommand.EndTime)][0]);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldFail_WhenNoteExceedsMaxAllowedLength()
    {
        var today = new DateOnly(2026, 10, 22);
        var note256Chars = new string('B', JobSeekerScheduleRules.MaxNoteLength + 1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "08:00",
            EndTime = "10:00",
            Note = note256Chars
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.Note)));
        Assert.Contains("must not exceed", ex.Errors[nameof(AddSpecificBusyDateCommand.Note)][0]);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldAccumulateMultipleErrors_WhenMultipleInputsAreInvalid()
    {
        var today = new DateOnly(2026, 10, 22);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(-5), // Lỗi 1: Quá khứ
            StartTime = "invalid-start",  // Lỗi 2: Sai định dạng
            EndTime = "invalid-end",      // Lỗi 3: Sai định dạng
            Note = new string('X', 300)   // Lỗi 4: Quá dài
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.BusyDate)));
        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.StartTime)));
        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.Note)));
    }

    // =========================================================================
    // PHẦN 2: UNIT TESTS CHO AddSpecificBusyDateHandler
    // =========================================================================

    [Fact]
    public async Task AddSpecificBusyDate_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser("js-001", isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "08:00",
            EndTime = "10:00"
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddSpecificBusyDate_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string? invalidUserId)
    {
        var currentUser = new FakeCurrentUser(invalidUserId, isAuthenticated: true);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "08:00",
            EndTime = "10:00"
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldThrowValidationException_BeforeAccessingRepository_WhenValidationFails()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        // Ngày hôm qua -> fail validation
        var pastDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(-1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = pastDate,
            StartTime = "08:00",
            EndTime = "10:00"
        };

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(0, repo.ExistsCallsCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldThrowAppException_WhenJobSeekerDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("js-nonexistent");
        var repo = new FakeJobSeekerRepository { JobSeekerExists = false };
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "08:00",
            EndTime = "10:00"
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.JobSeekerNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldCreateTimeSlot_WhenTimeSlotDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "08:30",
            EndTime = "11:15",
            Note = "Khung giờ mới chưa có trong hệ thống"
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(futureDate, result.Value.BusyDate);
        Assert.Equal("08:30", result.Value.StartTime);
        Assert.Equal("11:15", result.Value.EndTime);
        Assert.Equal("Khung giờ mới chưa có trong hệ thống", result.Value.Note);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldReuseExistingTimeSlot_WhenTimeSlotAlreadyExists()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        // Nạp sẵn time slot 07:00 - 08:00 (Id = 1)
        var futureDate1 = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var futureDate2 = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);

        var result1 = await handler.HandleAsync(new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate1,
            StartTime = "07:00",
            EndTime = "08:00",
            Note = "Ngày 1"
        });

        var result2 = await handler.HandleAsync(new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate2,
            StartTime = "07:00",
            EndTime = "08:00",
            Note = "Ngày 2"
        });

        Assert.True(result1.IsSuccess);
        Assert.True(result2.IsSuccess);
        // Cả 2 ngày đều tái sử dụng TimeSlotId = 1
        Assert.Equal(result1.Value.TimeSlotId, result2.Value.TimeSlotId);
        Assert.Equal(2, uow.SaveChangesCount);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldThrowAppException_WhenSpecificBusyDateAlreadyExistsOnSameDateAndTimeSlot()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(3);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "09:00",
            EndTime = "11:00",
            Note = "Lịch thi"
        };

        // Lần 1: Thành công
        var result = await handler.HandleAsync(command);
        Assert.True(result.IsSuccess);

        // Lần 2: Trùng ngày + trùng khung giờ -> Báo lỗi Conflict (2004)
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.SpecificBusyDateAlreadyExists.Code, ex.ErrorCode.Code);
        Assert.Equal(1, uow.SaveChangesCount); // Không tăng lần 2
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldTrimNote_AndStoreNull_WhenNoteIsWhitespaceOnly()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "13:00",
            EndTime = "15:00",
            Note = "   " // Whitespace
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Note);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldTrimNote_WhenNoteHasLeadingTrailingSpaces()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "13:00",
            EndTime = "15:00",
            Note = "  Họp đồ án nhóm  "
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("Họp đồ án nhóm", result.Value.Note);
    }

    [Fact]
    public async Task AddSpecificBusyDate_ShouldPropagateCancellationToken()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new AddSpecificBusyDateHandler(currentUser, repo, uow);

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(1);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "10:00",
            EndTime = "12:00"
        };

        await handler.HandleAsync(command, token);

        Assert.Equal(token, repo.PassedCancellationToken);
        Assert.Equal(token, uow.PassedCancellationToken);
    }

    // =========================================================================
    // PHẦN 3: UNIT TESTS CHO DeleteSpecificBusyDateHandler
    // =========================================================================

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser("js-001", isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new DeleteSpecificBusyDateCommand(1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeleteSpecificBusyDate_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string? invalidUserId)
    {
        var currentUser = new FakeCurrentUser(invalidUserId, isAuthenticated: true);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new DeleteSpecificBusyDateCommand(1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldThrowAppException_WhenCommandIsNull()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(null!));

        Assert.Equal(ErrorCode.SpecificBusyDateNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldThrowAppException_WhenSpecificBusyDateDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository(); // Danh sách rỗng
        var uow = new FakeUnitOfWork();
        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new DeleteSpecificBusyDateCommand(9999)));

        Assert.Equal(ErrorCode.SpecificBusyDateNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldThrowAppException_WhenSpecificBusyDateBelongsToAnotherUser()
    {
        var currentUser = new FakeCurrentUser("js-victim");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();

        // Tạo 1 ngày bận thuộc về user "js-other"
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        await repo.AddSpecificBusyDateAsync(new JobSeekerSpecificBusyDate
        {
            Id = 10,
            JobSeekerId = "js-other",
            BusyDate = futureDate,
            TimeSlotId = 1
        });

        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        // "js-victim" cố xóa mục id = 10 của "js-other" -> Không tìm thấy (404)
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new DeleteSpecificBusyDateCommand(10)));

        Assert.Equal(ErrorCode.SpecificBusyDateNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldRemoveSpecificBusyDate_AndCommitTransaction_WhenExists()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();

        // Thêm 1 ngày bận
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        var entry = new JobSeekerSpecificBusyDate
        {
            Id = 5,
            JobSeekerId = "js-001",
            BusyDate = futureDate,
            TimeSlotId = 1,
            Note = "Sắp xóa"
        };
        await repo.AddSpecificBusyDateAsync(entry);

        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var result = await handler.HandleAsync(new DeleteSpecificBusyDateCommand(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCount);
        // Kiểm tra trong repo đã bị xóa
        var checkDeleted = await repo.GetSpecificBusyDateByIdAsync(5, "js-001");
        Assert.Null(checkDeleted);
    }

    [Fact]
    public async Task DeleteSpecificBusyDate_ShouldPropagateCancellationToken()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        await repo.AddSpecificBusyDateAsync(new JobSeekerSpecificBusyDate
        {
            Id = 7,
            JobSeekerId = "js-001",
            BusyDate = futureDate,
            TimeSlotId = 1
        });

        var handler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        await handler.HandleAsync(new DeleteSpecificBusyDateCommand(7), token);

        Assert.Equal(token, repo.PassedCancellationToken);
        Assert.Equal(token, uow.PassedCancellationToken);
    }

    // =========================================================================
    // PHẦN 4: UNIT TESTS CHO Weekly Schedule (ValidateUpdateWeeklySchedule & Handler)
    // =========================================================================

    [Fact]
    public void ValidateUpdateWeeklySchedule_ShouldSucceed_WhenValidDaysAndSlotIdsProvided()
    {
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1, 2] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "wednesday", TimeSlotIds = [3] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "FRIDAY", TimeSlotIds = [1, 4] }
            ]
        };

        JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command);
    }

    [Fact]
    public void ValidateUpdateWeeklySchedule_ShouldSucceed_WhenDaysHaveEmptyTimeSlotIds()
    {
        // Xóa sạch các ô bận trong ngày (rảnh cả ngày)
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "SUNDAY", TimeSlotIds = null! }
            ]
        };

        JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command);
    }

    [Fact]
    public void ValidateUpdateWeeklySchedule_ShouldFail_WhenCommandOrDaysIsNull()
    {
        var ex1 = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(null!));
        Assert.True(ex1.Errors.ContainsKey("Days"));

        var ex2 = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(new UpdateWeeklyScheduleCommand { Days = null! }));
        Assert.True(ex2.Errors.ContainsKey("Days"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("SOMEDAY")]
    [InlineData("123")]
    public void ValidateUpdateWeeklySchedule_ShouldFail_WhenInvalidDayOfWeekProvided(string invalidDay)
    {
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = invalidDay, TimeSlotIds = [1] }
            ]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command));

        Assert.True(ex.Errors.ContainsKey("Days[0].DayOfWeek"));
    }

    [Fact]
    public void ValidateUpdateWeeklySchedule_ShouldFail_WhenDuplicateDayOfWeekProvided()
    {
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "monday", TimeSlotIds = [2] }
            ]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command));

        Assert.True(ex.Errors.ContainsKey("Days[1].DayOfWeek"));
        Assert.Contains("Duplicate schedule entry", ex.Errors["Days[1].DayOfWeek"][0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-999)]
    public void ValidateUpdateWeeklySchedule_ShouldFail_WhenTimeSlotIdIsZeroOrNegative(long invalidSlotId)
    {
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "TUESDAY", TimeSlotIds = [1, invalidSlotId] }
            ]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command));

        Assert.True(ex.Errors.ContainsKey("Days[0].TimeSlotIds"));
        Assert.Contains("positive integers", ex.Errors["Days[0].TimeSlotIds"][0]);
    }

    [Fact]
    public void ValidateUpdateWeeklySchedule_ShouldFail_WhenDuplicateTimeSlotIdsInSameDay()
    {
        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "THURSDAY", TimeSlotIds = [1, 2, 1] }
            ]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command));

        Assert.True(ex.Errors.ContainsKey("Days[0].TimeSlotIds"));
        Assert.Contains("Duplicate time slot IDs", ex.Errors["Days[0].TimeSlotIds"][0]);
    }

    [Fact]
    public async Task UpdateWeeklySchedule_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser("js-001", isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateWeeklyScheduleHandler(currentUser, repo, uow);

        var command = new UpdateWeeklyScheduleCommand
        {
            Days = [new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1] }]
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task UpdateWeeklySchedule_ShouldThrowAppException_WhenJobSeekerDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("js-missing");
        var repo = new FakeJobSeekerRepository { JobSeekerExists = false };
        var uow = new FakeUnitOfWork();
        var handler = new UpdateWeeklyScheduleHandler(currentUser, repo, uow);

        var command = new UpdateWeeklyScheduleCommand
        {
            Days = [new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1] }]
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.JobSeekerNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task UpdateWeeklySchedule_ShouldThrowAppException_WhenTimeSlotIdDoesNotBelongToHourlyGrid()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository(); // Chứa slot 1, 2, 3
        var uow = new FakeUnitOfWork();
        var handler = new UpdateWeeklyScheduleHandler(currentUser, repo, uow);

        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [999] } // 999 không có trong lưới 60 phút
            ]
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.ScheduleInvalidTimeSlotIds.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateWeeklySchedule_ShouldPersistWeeklySchedule_AndReturn7DaysDto_WhenInputsAreValid()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateWeeklyScheduleHandler(currentUser, repo, uow);

        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1, 2] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "FRIDAY", TimeSlotIds = [2] }
            ]
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Count); // Luôn trả về đủ 7 ngày

        var monday = result.Value.Single(d => d.DayOfWeek == "MONDAY");
        Assert.Equal(2, monday.BusySlots.Count);

        var friday = result.Value.Single(d => d.DayOfWeek == "FRIDAY");
        Assert.Single(friday.BusySlots);

        var sunday = result.Value.Single(d => d.DayOfWeek == "SUNDAY");
        Assert.Empty(sunday.BusySlots);

        Assert.Equal(1, uow.SaveChangesCount);
    }

    // =========================================================================
    // FAKE DEPENDENCIES CHO TEST
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated = true)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => "test@campusjob.vn";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }
        public CancellationToken PassedCancellationToken { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public bool JobSeekerExists { get; set; } = true;
        public int ExistsCallsCount { get; private set; }
        public CancellationToken PassedCancellationToken { get; private set; }

        private readonly List<TimeSlot> _timeSlots =
        [
            new() { Id = 1, StartTime = TimeSpan.FromHours(7), EndTime = TimeSpan.FromHours(8) },
            new() { Id = 2, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(9) },
            new() { Id = 3, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(10) }
        ];

        private readonly List<JobSeekerSchedule> _weeklySchedules = [];
        private readonly List<JobSeekerSpecificBusyDate> _specificBusyDates = [];

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ExistsCallsCount++;
            PassedCancellationToken = cancellationToken;
            return Task.FromResult(JobSeekerExists);
        }

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<TimeSlot>>(
                _timeSlots.Where(ts => (ts.EndTime - ts.StartTime) == TimeSpan.FromHours(1)).ToList());
        }

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(_weeklySchedules.ToList());
        }

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            foreach (var (day, slotIds) in busySlotsByDay)
            {
                _weeklySchedules.RemoveAll(s => s.DayOfWeek == day);
                var slots = slotIds.Select(id => new JobSeekerBusySlot
                {
                    TimeSlotId = id,
                    TimeSlot = _timeSlots.Single(t => t.Id == id)
                }).ToList();

                _weeklySchedules.Add(new JobSeekerSchedule
                {
                    JobSeekerId = jobSeekerId,
                    DayOfWeek = day,
                    JobSeekerBusySlots = slots
                });
            }
            return Task.CompletedTask;
        }

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            var existing = _timeSlots.FirstOrDefault(t => t.StartTime == startTime && t.EndTime == endTime);
            if (existing != null)
                return Task.FromResult(existing);

            var created = new TimeSlot
            {
                Id = _timeSlots.Count + 1,
                StartTime = startTime,
                EndTime = endTime
            };
            _timeSlots.Add(created);
            return Task.FromResult(created);
        }

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            return Task.FromResult(_specificBusyDates.Any(d =>
                d.JobSeekerId == jobSeekerId &&
                d.BusyDate == busyDate &&
                d.TimeSlotId == timeSlotId));
        }

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            if (entity.Id == 0)
                entity.Id = _specificBusyDates.Count + 1;

            entity.TimeSlot ??= _timeSlots.FirstOrDefault(t => t.Id == entity.TimeSlotId)
                ?? new TimeSlot { Id = entity.TimeSlotId, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(9) };

            _specificBusyDates.Add(entity);
            return Task.CompletedTask;
        }

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            return Task.FromResult(_specificBusyDates.FirstOrDefault(d => d.Id == id && d.JobSeekerId == jobSeekerId));
        }

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity)
        {
            _specificBusyDates.RemoveAll(d => d.Id == entity.Id && d.JobSeekerId == entity.JobSeekerId);
        }

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default)
        {
            PassedCancellationToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(
                _specificBusyDates.Where(d => d.JobSeekerId == jobSeekerId && d.BusyDate >= fromDate).ToList());
        }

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
    }
}
