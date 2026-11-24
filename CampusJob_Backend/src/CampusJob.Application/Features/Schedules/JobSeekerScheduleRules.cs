using System.Globalization;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules;

public static class JobSeekerScheduleRules
{
    public const int MaxNoteLength = 255;

    public static void ValidateUpdateWeeklySchedule(UpdateWeeklyScheduleCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        if (command == null || command.Days == null)
        {
            errors[nameof(command.Days)] = ["Weekly schedule days list is required."];
            throw new ValidationException(errors);
        }

        var seenDays = new HashSet<ScheduleDay>();
        for (var i = 0; i < command.Days.Count; i++)
        {
            var item = command.Days[i];
            if (item is null)
            {
                errors[$"Days[{i}]"] = ["Schedule day entry cannot be null."];
                continue;
            }

            var trimmedDay = item.DayOfWeek?.Trim();
            if (string.IsNullOrWhiteSpace(trimmedDay) ||
                int.TryParse(trimmedDay, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
                !Enum.TryParse<ScheduleDay>(trimmedDay, ignoreCase: true, out var parsedDay) ||
                !Enum.IsDefined(typeof(ScheduleDay), parsedDay))
            {
                errors[$"Days[{i}].DayOfWeek"] =
                    ["Invalid day of week. Allowed values: MONDAY, TUESDAY, WEDNESDAY, THURSDAY, FRIDAY, SATURDAY, SUNDAY."];
                continue;
            }

            if (!seenDays.Add(parsedDay))
            {
                errors[$"Days[{i}].DayOfWeek"] =
                    [$"Duplicate schedule entry for {parsedDay.ToString().ToUpperInvariant()}."];
            }

            if (item.TimeSlotIds != null && item.TimeSlotIds.Count > 0)
            {
                if (item.TimeSlotIds.Any(id => id <= 0))
                {
                    errors[$"Days[{i}].TimeSlotIds"] = ["Time slot IDs must be positive integers."];
                }
                else if (item.TimeSlotIds.Distinct().Count() != item.TimeSlotIds.Count)
                {
                    errors[$"Days[{i}].TimeSlotIds"] =
                        [$"Duplicate time slot IDs are not allowed within {parsedDay.ToString().ToUpperInvariant()}."];
                }
            }
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static (TimeSpan StartTime, TimeSpan EndTime) ValidateAddSpecificBusyDate(
        AddSpecificBusyDateCommand command,
        DateOnly todayInVietnam)
    {
        var errors = new Dictionary<string, string[]>();

        if (command == null)
        {
            errors["Command"] = ["Command payload is required."];
            throw new ValidationException(errors);
        }

        // 1. Không cho phép chọn ngày trong quá khứ (SRS 6.3)
        if (command.BusyDate < todayInVietnam)
        {
            errors[nameof(command.BusyDate)] =
                ["Busy date cannot be in the past."];
        }

        // 2. Kiểm tra định dạng giờ HH:mm nghiêm ngặt (00:00 - 23:59; chặn giây khác 00 và AM/PM)
        var isStartValid = TryParseTimeOfDay(command.StartTime, out var startTime);
        if (!isStartValid)
        {
            errors[nameof(command.StartTime)] =
                ["Start time is required and must be a valid time in HH:mm format (00:00 to 23:59)."];
        }

        var isEndValid = TryParseTimeOfDay(command.EndTime, out var endTime);
        if (!isEndValid)
        {
            errors[nameof(command.EndTime)] =
                ["End time is required and must be a valid time in HH:mm format (00:00 to 23:59)."];
        }

        // 3. Kiểm tra StartTime < EndTime; từ chối khoảng thời gian qua đêm (SDD IV.2.3)
        if (isStartValid && isEndValid && startTime >= endTime)
        {
            errors[nameof(command.EndTime)] =
                ["End time must be strictly later than start time on the same day. Cross-midnight ranges are not supported."];
        }

        // 4. Kiểm tra độ dài Note tối đa 255 ký tự (SDD 3.15)
        if (!string.IsNullOrWhiteSpace(command.Note) && command.Note.Trim().Length > MaxNoteLength)
        {
            errors[nameof(command.Note)] =
                [$"Note must not exceed {MaxNoteLength} characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return (startTime, endTime);
    }

    private static bool TryParseTimeOfDay(string? input, out TimeSpan result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var trimmed = input.Trim();
        if (!TimeOnly.TryParseExact(
                trimmed,
                ["HH:mm", "H:mm", "HH:mm:00", "H:mm:00"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var timeOnly))
        {
            return false;
        }

        result = new TimeSpan(timeOnly.Hour, timeOnly.Minute, 0);
        return true;
    }
}
