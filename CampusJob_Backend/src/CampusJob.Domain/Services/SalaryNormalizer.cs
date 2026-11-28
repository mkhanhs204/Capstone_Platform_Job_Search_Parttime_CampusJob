using System.Text.Json;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Domain.Services;

/// <summary>
/// Cung cấp các quy tắc nghiệp vụ quy đổi và định dạng mức lương theo các đơn vị khác nhau
/// (HOURLY, SHIFT, DAILY, MONTHLY, PROJECT) về mức lương theo giờ tương đương (Equivalent Hourly Rate)
/// phục vụ thuật toán matching và so khớp với kỳ vọng lương của sinh viên.
/// </summary>
public static class SalaryNormalizer
{
    public const double StandardWorkingHoursPerDay = 8.0;
    public const double StandardWeeksPerMonth = 4.33; // Trung bình 52 tuần / 12 tháng = 4.333
    public const double StandardParttimeMonthlyHours = 80.0; // Chuẩn sinh viên part-time ~20h/tuần x 4 tuần
    public const double DefaultShiftDurationHours = 4.0; // Ca làm việc part-time tiêu chuẩn

    /// <summary>
    /// Quy đổi mức lương của tin tuyển dụng về mức lương theo giờ tương đương (VNĐ/giờ)
    /// dựa trên JobType, SalaryType và ca làm việc (JobTimeSlots / RecurringShifts).
    /// </summary>
    public static decimal CalculateEquivalentHourlyRate(Job job)
    {
        if (job == null || !job.Salary.HasValue || job.Salary.Value <= 0)
            return 0m;

        var salary = job.Salary.Value;

        switch (job.SalaryType)
        {
            case SalaryType.Hourly:
                return salary;

            case SalaryType.Shift:
            {
                var durationHours = GetRepresentativeShiftDurationHours(job);
                return durationHours > 0 ? Math.Round(salary / (decimal)durationHours, 0) : salary;
            }

            case SalaryType.Daily:
            {
                var dailyHours = GetRepresentativeDailyHours(job);
                return dailyHours > 0
                    ? Math.Round(salary / (decimal)dailyHours, 0)
                    : Math.Round(salary / (decimal)StandardWorkingHoursPerDay, 0);
            }

            case SalaryType.Monthly:
            {
                var monthlyHours = GetRepresentativeMonthlyHours(job);
                return monthlyHours > 0
                    ? Math.Round(salary / (decimal)monthlyHours, 0)
                    : Math.Round(salary / (decimal)StandardParttimeMonthlyHours, 0);
            }

            case SalaryType.Project:
            default:
                // Đối với dự án / khoán việc, không có giờ cố định
                return salary;
        }
    }

    /// <summary>
    /// Lấy thời lượng ca làm việc đại diện (tính bằng giờ)
    /// </summary>
    public static double GetRepresentativeShiftDurationHours(Job job)
    {
        if (job.JobType == JobType.SpecificShift && job.JobTimeSlots != null && job.JobTimeSlots.Count > 0)
        {
            var validSlots = job.JobTimeSlots
                .Where(s => ShiftTimeRules.IsValidTimeBounds(s.StartTime, s.EndTime))
                .ToList();

            if (validSlots.Count > 0)
            {
                var avg = validSlots.Average(s => ShiftTimeRules.GetShiftDuration(s.StartTime, s.EndTime).TotalHours);
                if (avg > 0) return avg;
            }
        }
        else if (job.JobType == JobType.RecurringParttime && job.RecurringShifts != null && job.RecurringShifts.Count > 0)
        {
            var validRecurring = job.RecurringShifts
                .Where(r => ShiftTimeRules.IsValidTimeBounds(r.StartTime, r.EndTime))
                .ToList();

            if (validRecurring.Count > 0)
            {
                var avg = validRecurring.Average(r => ShiftTimeRules.GetShiftDuration(r.StartTime, r.EndTime).TotalHours);
                if (avg > 0) return avg;
            }
        }

        return DefaultShiftDurationHours;
    }

    /// <summary>
    /// Lấy tổng số giờ làm việc trung bình trong 1 ngày (tính bằng giờ)
    /// </summary>
    public static double GetRepresentativeDailyHours(Job job)
    {
        if (job.JobType == JobType.SpecificShift && job.JobTimeSlots != null && job.JobTimeSlots.Count > 0)
        {
            var validSlots = job.JobTimeSlots
                .Where(s => ShiftTimeRules.IsValidTimeBounds(s.StartTime, s.EndTime))
                .GroupBy(s => s.WorkDate)
                .ToList();

            if (validSlots.Count > 0)
            {
                var avgDaily = validSlots.Average(g => g.Sum(s => ShiftTimeRules.GetShiftDuration(s.StartTime, s.EndTime).TotalHours));
                if (avgDaily > 0) return avgDaily;
            }
        }
        else if (job.JobType == JobType.RecurringParttime && job.RecurringShifts != null && job.RecurringShifts.Count > 0)
        {
            var validRecurring = job.RecurringShifts
                .Where(r => ShiftTimeRules.IsValidTimeBounds(r.StartTime, r.EndTime))
                .ToList();

            if (validRecurring.Count > 0)
            {
                var avgDaily = validRecurring.Average(r => ShiftTimeRules.GetShiftDuration(r.StartTime, r.EndTime).TotalHours);
                if (avgDaily > 0) return avgDaily;
            }
        }

        return StandardWorkingHoursPerDay;
    }

    /// <summary>
    /// Lấy tổng số giờ làm việc trung bình trong 1 tháng (tính bằng giờ)
    /// </summary>
    public static double GetRepresentativeMonthlyHours(Job job)
    {
        if (job.RecurringShifts != null && job.RecurringShifts.Count > 0)
        {
            var validRecurring = job.RecurringShifts
                .Where(r => ShiftTimeRules.IsValidTimeBounds(r.StartTime, r.EndTime))
                .ToList();

            if (validRecurring.Count > 0)
            {
                var avgWeeklyHours = validRecurring.Average(r =>
                {
                    var daysCount = CountDaysOfWeek(r.DaysOfWeek);
                    var duration = ShiftTimeRules.GetShiftDuration(r.StartTime, r.EndTime).TotalHours;
                    return daysCount * duration;
                });

                if (avgWeeklyHours > 0)
                {
                    return avgWeeklyHours * StandardWeeksPerMonth;
                }
            }
        }

        return StandardParttimeMonthlyHours;
    }

    /// <summary>
    /// Đếm số ngày trong tuần từ mảng JSON DaysOfWeek (ví dụ: "[1, 3, 5]" => 3)
    /// </summary>
    public static int CountDaysOfWeek(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return 1;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                var count = doc.RootElement.GetArrayLength();
                return count > 0 ? count : 1;
            }
        }
        catch
        {
            // Bỏ qua nếu json không hợp lệ
        }

        return 1;
    }

    private static readonly System.Globalization.CultureInfo ViCulture = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>
    /// Định dạng chuỗi hiển thị mức lương kèm đơn vị tiếng Việt
    /// </summary>
    public static string FormatSalary(decimal? salary, SalaryType salaryType)
    {
        if (!salary.HasValue || salary.Value <= 0)
            return "Thỏa thuận";

        var unit = salaryType switch
        {
            SalaryType.Shift => "ca",
            SalaryType.Daily => "ngày",
            SalaryType.Monthly => "tháng",
            SalaryType.Project => "dự án",
            _ => "giờ"
        };

        return $"{salary.Value.ToString("N0", ViCulture)} VNĐ/{unit}";
    }
}
