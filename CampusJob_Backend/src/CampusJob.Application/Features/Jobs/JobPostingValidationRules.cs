using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs;

public static class JobPostingValidationRules
{
    public const int MinTitleLength = 5;
    public const int MaxTitleLength = 150;
    public const int MaxDraftJobsPerRecruiter = 10;

    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 2000;

    public const int MaxRequirementsLength = 2000;

    public const int MinAddressLength = 5;
    public const int MaxAddressLength = 255;

    public const decimal MinHourlySalary = 10_000m;
    public const decimal MaxHourlySalary = 1_000_000m;

    public const decimal MinShiftSalary = 50_000m;
    public const decimal MaxShiftSalary = 5_000_000m;

    public const decimal MinDailySalary = 100_000m;
    public const decimal MaxDailySalary = 10_000_000m;

    public const decimal MinMonthlySalary = 1_000_000m;
    public const decimal MaxMonthlySalary = 50_000_000m;

    public const decimal MinProjectSalary = 50_000m;
    public const decimal MaxProjectSalary = 100_000_000m;

    public const decimal MinSalary = MinHourlySalary;
    public const decimal MaxSalary = 100_000_000m;

    public static readonly TimeSpan MinShiftDuration = ShiftTimeRules.MinShiftDuration;
    public static readonly TimeSpan MaxShiftDuration = ShiftTimeRules.MaxShiftDuration;

    public const int MinShiftVacancies = 1;
    public const int MaxShiftVacancies = 20;
    public const int MaxShiftsPerJob = 10;
    public const int MaxRecurringShiftsPerJob = 10;
    public const int MaxJobLifetimeDays = 60;

    public static void EnsurePositiveJobId(long jobId)
    {
        if (jobId <= 0)
            throw new ValidationException("JobId", "A valid JobId greater than 0 is required.");
    }

    public static void EnsurePositiveJobAndApplicationId(long jobId, long applicationId)
    {
        var errors = new Dictionary<string, string[]>();
        if (jobId <= 0)
            errors["JobId"] = ["A valid JobId greater than 0 is required."];
        if (applicationId <= 0)
            errors["ApplicationId"] = ["A valid ApplicationId greater than 0 is required."];

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateCoreFields(
        string? title,
        string? description,
        string? requirements,
        string? address,
        decimal? salary,
        double? latitude,
        double? longitude,
        Dictionary<string, string[]> errors,
        SalaryType salaryType = SalaryType.Hourly,
        bool isRemote = false)
    {
        // Tieu de
        if (string.IsNullOrWhiteSpace(title))
        {
            errors["Title"] = ["Job title is required."];
        }
        else
        {
            var trimmedTitle = title.Trim();
            if (trimmedTitle.Length < MinTitleLength)
                errors["Title"] = [$"Job title must be at least {MinTitleLength} characters."];
            else if (trimmedTitle.Length > MaxTitleLength)
                errors["Title"] = [$"Job title cannot exceed {MaxTitleLength} characters."];
        }

        // Mo ta cong viec
        if (string.IsNullOrWhiteSpace(description))
        {
            errors["Description"] = ["Job description is required."];
        }
        else
        {
            var trimmedDesc = description.Trim();
            if (trimmedDesc.Length < MinDescriptionLength)
                errors["Description"] = [$"Job description must be at least {MinDescriptionLength} characters."];
            else if (trimmedDesc.Length > MaxDescriptionLength)
                errors["Description"] = [$"Job description cannot exceed {MaxDescriptionLength} characters."];
        }

        // Yeu cau cong viec (tuy chon, toi da 2000 ky tu)
        if (!string.IsNullOrWhiteSpace(requirements) && requirements.Trim().Length > MaxRequirementsLength)
        {
            errors["Requirements"] = [$"Requirements cannot exceed {MaxRequirementsLength} characters."];
        }

        // Dia chi lam viec
        if (isRemote)
        {
            // Voi tin lam viec Online / Tu xa, dia chi vat ly la tuy chon (khong bat buoc)
            if (!string.IsNullOrWhiteSpace(address))
            {
                var trimmedAddress = address.Trim();
                if (trimmedAddress.Length > MaxAddressLength)
                    errors["Address"] = [$"Workplace address cannot exceed {MaxAddressLength} characters."];
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                errors["Address"] = ["Workplace address is required."];
            }
            else
            {
                var trimmedAddress = address.Trim();
                if (trimmedAddress.Length < MinAddressLength)
                    errors["Address"] = [$"Workplace address must be at least {MinAddressLength} characters."];
                else if (trimmedAddress.Length > MaxAddressLength)
                    errors["Address"] = [$"Workplace address cannot exceed {MaxAddressLength} characters."];
            }
        }

        // Muc luong (bat buoc)
        if (!salary.HasValue)
        {
            errors["Salary"] = ["Salary is required."];
        }
        else
        {
            if (decimal.Truncate(salary.Value) != salary.Value)
            {
                errors["Salary"] = ["Salary must be a whole integer amount without decimals."];
            }
            else
            {
                var (min, max, unitName) = salaryType switch
                {
                    SalaryType.Shift => (MinShiftSalary, MaxShiftSalary, "VNĐ/shift"),
                    SalaryType.Daily => (MinDailySalary, MaxDailySalary, "VNĐ/day"),
                    SalaryType.Monthly => (MinMonthlySalary, MaxMonthlySalary, "VNĐ/month"),
                    SalaryType.Project => (MinProjectSalary, MaxProjectSalary, "VNĐ/project"),
                    _ => (MinHourlySalary, MaxHourlySalary, "VNĐ/hour")
                };

                if (salary.Value < min || salary.Value > max)
                {
                    errors["Salary"] = [$"Salary for {salaryType} must be between {min:N0} and {max:N0} {unitName}."];
                }
            }
        }

        // Toa do GPS (cung co hoac cung rong)
        if (latitude.HasValue != longitude.HasValue)
        {
            errors["Location"] = ["Both Latitude and Longitude must be provided together, or both omitted."];
        }
        else if (latitude.HasValue && longitude.HasValue)
        {
            if (latitude.Value is < -90 or > 90)
                errors["Latitude"] = ["Latitude must be between -90 and 90."];
            if (longitude.Value is < -180 or > 180)
                errors["Longitude"] = ["Longitude must be between -180 and 180."];
        }
    }


    public static void ValidateSalaryTypeForJobType(
        JobType jobType,
        SalaryType salaryType,
        Dictionary<string, string[]> errors)
    {
        switch (jobType)
        {
            case JobType.SpecificShift:
                if (salaryType == SalaryType.Monthly)
                    errors["SalaryType"] = ["Specific shift jobs do not support monthly salary."];
                else if (salaryType == SalaryType.Project)
                    errors["SalaryType"] = ["Specific shift jobs do not support project salary."];
                break;

            case JobType.RecurringParttime:
                if (salaryType == SalaryType.Project)
                    errors["SalaryType"] = ["Recurring part-time jobs do not support project salary."];
                break;

            case JobType.ProjectDeadline:
                if (salaryType != SalaryType.Project)
                    errors["SalaryType"] = ["Project deadline jobs only support project salary (VNĐ/project)."];
                break;
        }
    }

    public static void ValidateShifts<TShift>(
        IReadOnlyList<TShift>? shifts,
        bool isCreate,
        Dictionary<string, string[]> errors) where TShift : IJobShiftInput
    {
        if (shifts is null || shifts.Count == 0)
        {
            errors["Shifts"] = ["At least one work shift (job_time_slot) is required."];
            return;
        }

        if (shifts.Count > MaxShiftsPerJob)
        {
            errors["Shifts"] = [$"A job posting cannot contain more than {MaxShiftsPerJob} work shifts."];
            return;
        }

        var shiftErrors = new List<string>();
        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc));

        // Kiem tra duplicate Id neu co
        var duplicateShiftIds = shifts
            .Where(s => s.Id.HasValue)
            .GroupBy(s => s.Id!.Value)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateShiftIds.Count > 0)
            shiftErrors.Add($"Duplicate shift Id(s) in request: {string.Join(", ", duplicateShiftIds)}.");

        for (int i = 0; i < shifts.Count; i++)
        {
            var shift = shifts[i];
            var isValidTime = ShiftTimeRules.IsValidTimeBounds(shift.StartTime, shift.EndTime);

            // Ca moi khong duoc o qua khu (theo gio Viet Nam) hoac da qua gio bat dau trong hom nay
            if (isCreate || !shift.Id.HasValue)
            {
                if (shift.WorkDate < today)
                {
                    shiftErrors.Add($"Shift #{i + 1}: WorkDate ({shift.WorkDate:yyyy-MM-dd}) cannot be in the past.");
                }
                else if (isValidTime && VietnamTimeHelper.GetShiftStartUtc(shift.WorkDate, shift.StartTime) <= nowUtc)
                {
                    shiftErrors.Add($"Shift #{i + 1}: Shift start time ({shift.WorkDate:yyyy-MM-dd} {shift.StartTime:hh\\:mm}) must be in the future.");
                }
            }

            if (!isValidTime)
            {
                shiftErrors.Add($"Shift #{i + 1}: StartTime ({shift.StartTime}) and EndTime ({shift.EndTime}) must be valid times within 00:00-24:00 and cannot be identical.");
            }
            else
            {
                var duration = ShiftTimeRules.GetShiftDuration(shift.StartTime, shift.EndTime);
                if (duration < MinShiftDuration)
                    shiftErrors.Add($"Shift #{i + 1}: Shift duration must be at least 1 hour ({duration.TotalMinutes} minutes provided).");
                else if (duration > MaxShiftDuration)
                    shiftErrors.Add($"Shift #{i + 1}: Shift duration cannot exceed {MaxShiftDuration.TotalHours:0} hours ({duration.TotalHours:0.#} hours provided).");
            }

            if (shift.Vacancies < MinShiftVacancies || shift.Vacancies > MaxShiftVacancies)
                shiftErrors.Add($"Shift #{i + 1}: Vacancies must be an integer between {MinShiftVacancies} and {MaxShiftVacancies}.");
        }

        // Kiem tra cac ca khong duoc giao nhau (bao gom ca truong hop ca qua dem ngay D tran sang sang ngay D + 1)
        var validTimedShifts = shifts
            .Select((s, index) => new
            {
                Shift = s,
                Index = index + 1,
                IsTimeValid = s.WorkDate != DateOnly.MinValue
                              && ShiftTimeRules.IsValidTimeBounds(s.StartTime, s.EndTime)
            })
            .Where(x => x.IsTimeValid)
            .Select(x =>
            {
                var (startUtc, endUtc) = VietnamTimeHelper.GetShiftIntervalUtc(x.Shift.WorkDate, x.Shift.StartTime, x.Shift.EndTime);
                return new
                {
                    x.Shift,
                    x.Index,
                    StartUtc = startUtc,
                    EndUtc = endUtc
                };
            })
            .OrderBy(x => x.StartUtc)
            .ThenBy(x => x.EndUtc)
            .ToList();

        for (int i = 0; i < validTimedShifts.Count; i++)
        {
            for (int j = i + 1; j < validTimedShifts.Count; j++)
            {
                var current = validTimedShifts[i];
                var next = validTimedShifts[j];

                if (next.StartUtc >= current.EndUtc)
                    break;

                if (current.StartUtc < next.EndUtc && next.StartUtc < current.EndUtc)
                {
                    var currentNextDay = ShiftTimeRules.IsOvernightShift(current.Shift.StartTime, current.Shift.EndTime) ? " (+1d)" : "";
                    var nextNextDay = ShiftTimeRules.IsOvernightShift(next.Shift.StartTime, next.Shift.EndTime) ? " (+1d)" : "";
                    shiftErrors.Add(
                        $"Shift #{current.Index} and Shift #{next.Index} on {current.Shift.WorkDate:yyyy-MM-dd} overlap ({current.Shift.StartTime:hh\\:mm}-{current.Shift.EndTime:hh\\:mm}{currentNextDay} vs {next.Shift.WorkDate:yyyy-MM-dd} {next.Shift.StartTime:hh\\:mm}-{next.Shift.EndTime:hh\\:mm}{nextNextDay}).");
                }
            }
        }

        if (shiftErrors.Count > 0)
            errors["Shifts"] = shiftErrors.ToArray();
    }

    public static void ValidateApplicationDeadline(
        DateTime? expiredAtUtc,
        Dictionary<string, string[]> errors)
        => ValidateApplicationDeadline(expiredAtUtc, DateTime.UtcNow, errors);

    private static void ValidateApplicationDeadline(
        DateTime? expiredAtUtc,
        DateTime nowUtc,
        Dictionary<string, string[]> errors)
    {
        if (!expiredAtUtc.HasValue)
        {
            errors["ExpiredAtUtc"] = ["Application deadline (ExpiredAtUtc) is required."];
            return;
        }

        if (expiredAtUtc.Value <= nowUtc)
        {
            errors["ExpiredAtUtc"] = ["Job expiration time must be in the future."];
            return;
        }

        ValidateMaxJobLifetime(expiredAtUtc, nowUtc, errors);
    }

    public static void ValidateMaxJobLifetime(
        DateTime? expiredAtUtc,
        DateTime referenceUtc,
        Dictionary<string, string[]> errors)
    {
        if (!expiredAtUtc.HasValue)
            return;

        if (expiredAtUtc.Value > referenceUtc.AddDays(MaxJobLifetimeDays))
        {
            errors["ExpiredAtUtc"] = [$"Application deadline cannot exceed {MaxJobLifetimeDays} days from job publication."];
        }
    }

    public static void ValidateDeadline<TShift>(
        DateTime? expiredAtUtc,
        IReadOnlyList<TShift>? shifts,
        Dictionary<string, string[]> errors) where TShift : IJobShiftInput
    {
        ValidateApplicationDeadline(expiredAtUtc, errors);

        if (!errors.ContainsKey("ExpiredAtUtc") && expiredAtUtc.HasValue && shifts is { Count: > 0 })
        {
            var nowUtc = DateTime.UtcNow;
            var todayVn = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc));
            var relevantShifts = shifts
                .Where(s => (!s.Id.HasValue || s.WorkDate >= todayVn)
                    && s.WorkDate != DateOnly.MinValue
                    && ShiftTimeRules.IsValidTimeBounds(s.StartTime, s.EndTime))
                .ToList();
            if (relevantShifts.Count > 0)
            {
                var earliestShift = relevantShifts
                    .Select(s => new { Shift = s, StartUtc = VietnamTimeHelper.GetShiftStartUtc(s.WorkDate, s.StartTime) })
                    .OrderBy(x => x.StartUtc)
                    .First();
                if (expiredAtUtc.Value > earliestShift.StartUtc)
                {
                    errors["ExpiredAtUtc"] = [$"Application deadline cannot be after the earliest shift start time ({earliestShift.Shift.WorkDate:yyyy-MM-dd} {earliestShift.Shift.StartTime:hh\\:mm} VN)."];
                }
            }
        }
    }

    public static void ValidateRecurringDeadline<TRecurring>(
        DateTime? expiredAtUtc,
        IReadOnlyList<TRecurring>? recurringShifts,
        Dictionary<string, string[]> errors) where TRecurring : IRecurringShiftInput
    {
        ValidateApplicationDeadline(expiredAtUtc, errors);

        if (!errors.ContainsKey("ExpiredAtUtc") && expiredAtUtc.HasValue && recurringShifts is { Count: > 0 })
        {
            var todayVn = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(DateTime.UtcNow));
            var relevantGroups = recurringShifts
                .Where(r => (!r.Id.HasValue || r.StartDate >= todayVn)
                    && ShiftTimeRules.IsValidTimeBounds(r.StartTime, r.EndTime))
                .ToList();
            if (relevantGroups.Count > 0)
            {
                var earliestFirstStarts = relevantGroups
                    .Select(r =>
                    {
                        var workDates = VietnamTimeHelper.GetRecurringWorkDates(r.StartDate, r.EndDate, r.DaysOfWeek);
                        var firstDate = workDates?.First ?? r.StartDate;
                        return new { FirstDate = firstDate, StartTime = r.StartTime, StartUtc = VietnamTimeHelper.GetShiftStartUtc(firstDate, r.StartTime) };
                    })
                    .OrderBy(x => x.StartUtc)
                    .First();

                if (expiredAtUtc.Value > earliestFirstStarts.StartUtc)
                {
                    errors["ExpiredAtUtc"] = [$"Application deadline cannot be after the earliest recurring shift start time ({earliestFirstStarts.FirstDate:yyyy-MM-dd} {earliestFirstStarts.StartTime:hh\\:mm} VN)."];
                }
            }
        }
    }

    public static void ValidateRecurringShifts<TRecurring>(
        IReadOnlyList<TRecurring>? recurringShifts,
        Dictionary<string, string[]> errors,
        bool isCreate = true) where TRecurring : IRecurringShiftInput
    {
        if (recurringShifts is null || recurringShifts.Count == 0)
        {
            errors["RecurringShifts"] = ["At least one recurring shift group is required for recurring part-time jobs."];
            return;
        }

        if (recurringShifts.Count > MaxRecurringShiftsPerJob)
        {
            errors["RecurringShifts"] = [$"A job posting cannot contain more than {MaxRecurringShiftsPerJob} recurring shift groups."];
            return;
        }

        var nowUtc = DateTime.UtcNow;
        var todayVn = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(nowUtc));
        var shiftErrors = new List<string>();
        for (int i = 0; i < recurringShifts.Count; i++)
        {
            var shift = recurringShifts[i];
            if (!string.IsNullOrWhiteSpace(shift.ShiftName) && shift.ShiftName.Trim().Length > 100)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: Shift name cannot exceed 100 characters.");
            }

            if ((isCreate || !shift.Id.HasValue) && shift.StartDate < todayVn)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: StartDate ({shift.StartDate:yyyy-MM-dd}) cannot be in the past.");
            }

            var validDays = HasValidRecurringDays(shift.DaysOfWeek);
            var validTime = ShiftTimeRules.IsValidTimeBounds(shift.StartTime, shift.EndTime);
            (DateOnly First, DateOnly Last)? workDates = null;

            if (!validDays)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: DaysOfWeek must be a non-empty JSON array of integers from 1 to 7.");
            }
            else if (shift.StartDate <= shift.EndDate)
            {
                workDates = VietnamTimeHelper.GetRecurringWorkDates(shift.StartDate, shift.EndDate, shift.DaysOfWeek);
                if (workDates is null)
                {
                    shiftErrors.Add($"Recurring shift #{i + 1}: The selected weekdays must occur at least once in the date range.");
                }
                else if ((isCreate || !shift.Id.HasValue)
                    && validTime
                    && workDates.Value.First == todayVn
                    && VietnamTimeHelper.GetShiftStartUtc(workDates.Value.First, shift.StartTime) <= nowUtc)
                {
                    shiftErrors.Add($"Recurring shift #{i + 1}: First shift start time ({workDates.Value.First:yyyy-MM-dd} {shift.StartTime:hh\\:mm}) must be in the future.");
                }
            }

            if (!validTime)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: StartTime ({shift.StartTime}) and EndTime ({shift.EndTime}) must be valid times within 00:00-24:00 and cannot be identical.");
            }
            else
            {
                var duration = ShiftTimeRules.GetShiftDuration(shift.StartTime, shift.EndTime);
                if (duration < MinShiftDuration)
                    shiftErrors.Add($"Recurring shift #{i + 1}: Shift duration must be at least 1 hour ({duration.TotalMinutes} minutes provided).");
                else if (duration > MaxShiftDuration)
                    shiftErrors.Add($"Recurring shift #{i + 1}: Shift duration cannot exceed {MaxShiftDuration.TotalHours:0} hours ({duration.TotalHours:0.#} hours provided).");
            }

            if (shift.EndDate < shift.StartDate)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: EndDate ({shift.EndDate:yyyy-MM-dd}) cannot be before StartDate ({shift.StartDate:yyyy-MM-dd}).");
            }

            if (shift.Vacancies < MinShiftVacancies || shift.Vacancies > MaxShiftVacancies)
            {
                shiftErrors.Add($"Recurring shift #{i + 1}: Vacancies must be an integer between {MinShiftVacancies} and {MaxShiftVacancies}.");
            }
        }

        // Chi chan nhom ca lap trung het lich (cung DaysOfWeek, StartTime, EndTime va giao khoang ngay)
        // Cho phep linh hoat cac nhom ca goi dau gio cao diem hoac khac thu cung khung gio.
        for (int i = 0; i < recurringShifts.Count; i++)
        {
            var a = recurringShifts[i];
            if (!HasValidRecurringDays(a.DaysOfWeek) || !ShiftTimeRules.IsValidTimeBounds(a.StartTime, a.EndTime) || a.EndDate < a.StartDate)
                continue;

            var daysA = NormalizeRecurringDays(a.DaysOfWeek);
            for (int j = i + 1; j < recurringShifts.Count; j++)
            {
                var b = recurringShifts[j];
                if (!HasValidRecurringDays(b.DaysOfWeek) || !ShiftTimeRules.IsValidTimeBounds(b.StartTime, b.EndTime) || b.EndDate < b.StartDate)
                    continue;

                var daysB = NormalizeRecurringDays(b.DaysOfWeek);
                bool dateRangesOverlap = a.StartDate <= b.EndDate && b.StartDate <= a.EndDate;
                if (dateRangesOverlap
                    && a.StartTime == b.StartTime
                    && a.EndTime == b.EndTime
                    && string.Equals(daysA, daysB, StringComparison.Ordinal))
                {
                    shiftErrors.Add(
                        $"Recurring shift #{i + 1} and Recurring shift #{j + 1} have identical schedule ({a.StartTime:hh\\:mm}-{a.EndTime:hh\\:mm}) on overlapping dates.");
                }
            }
        }

        if (shiftErrors.Count > 0)
            errors["RecurringShifts"] = shiftErrors.ToArray();
    }

    public static string NormalizeRecurringDays(string? daysOfWeek)
    {
        if (string.IsNullOrWhiteSpace(daysOfWeek))
            return string.Empty;

        try
        {
            using var document = JsonDocument.Parse(daysOfWeek);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return daysOfWeek.Trim();

            var normalized = new SortedSet<int>();
            foreach (var day in document.RootElement.EnumerateArray())
            {
                if (day.ValueKind != JsonValueKind.Number || !day.TryGetInt32(out var value) || value is < 1 or > 7)
                    return daysOfWeek.Trim();
                normalized.Add(value);
            }

            return normalized.Count == 0 ? daysOfWeek.Trim() : JsonSerializer.Serialize(normalized);
        }
        catch (JsonException)
        {
            return daysOfWeek.Trim();
        }
    }

    private static bool HasValidRecurringDays(string? daysOfWeek)
    {
        if (string.IsNullOrWhiteSpace(daysOfWeek))
            return false;

        try
        {
            using var document = JsonDocument.Parse(daysOfWeek);
            var days = document.RootElement;
            return days.ValueKind == JsonValueKind.Array &&
                days.GetArrayLength() > 0 &&
                days.EnumerateArray().All(day =>
                    day.ValueKind == JsonValueKind.Number &&
                    day.TryGetInt32(out var value) &&
                    value is >= 1 and <= 7);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string GenerateDefaultShiftName(TimeSpan startTime, TimeSpan endTime)
    {
        var startHours = startTime.Hours;
        var endHours = endTime.Hours;

        string period;
        if (startHours >= 5 && startHours < 12)
        {
            period = endHours > 16 ? "Ca cả ngày" : "Ca sáng";
        }
        else if (startHours >= 12 && startHours < 18)
        {
            period = "Ca chiều";
        }
        else if (startHours >= 18 && startHours < 23)
        {
            period = "Ca tối";
        }
        else
        {
            period = "Ca đêm";
        }

        var startStr = startTime.ToString(@"hh\:mm");
        var endStr = endTime.ToString(@"hh\:mm");
        return $"{period} ({startStr} – {endStr})";
    }

    public static void ValidateProjectDeadline(
        DateTime? deadline,
        int vacancies,
        Dictionary<string, string[]> errors)
    {
        ValidateProjectDeadline(deadline, vacancies, null, errors);
    }

    public static void ValidateProjectDeadline(
        DateTime? deadline,
        int vacancies,
        DateTime? expiredAtUtc,
        Dictionary<string, string[]> errors)
    {
        ValidateProjectDeliveryDeadline(deadline, DateTime.UtcNow, errors);

        if (vacancies < MinShiftVacancies || vacancies > MaxShiftVacancies)
        {
            errors["Vacancies"] = [$"Vacancies for project-based job must be between {MinShiftVacancies} and {MaxShiftVacancies}."];
        }

        if (deadline.HasValue && expiredAtUtc.HasValue && expiredAtUtc.Value >= deadline.Value)
        {
            errors["ExpiredAtUtc"] = ["Application deadline must be strictly before the project delivery deadline."];
        }
    }

    public static void ValidateProjectDeadlineTimes(DateTime? expiredAtUtc, DateTime? deadline, DateTime nowUtc,
        Dictionary<string, string[]> errors)
    {
        ValidateApplicationDeadline(expiredAtUtc, nowUtc, errors);
        ValidateProjectDeliveryDeadline(deadline, nowUtc, errors);
    }

    private static void ValidateProjectDeliveryDeadline(DateTime? deadline, DateTime nowUtc,
        Dictionary<string, string[]> errors)
    {
        if (!deadline.HasValue)
            errors["Deadline"] = ["Deadline is required for project-based jobs."];
        else if (deadline.Value <= nowUtc)
            errors["Deadline"] = ["Project deadline must be in the future."];
    }
}
