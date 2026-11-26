using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using Xunit;

namespace CampusJob.Domain.Tests;

public class SalaryNormalizerTests
{
    [Fact]
    public void CalculateEquivalentHourlyRate_ShouldReturnRawSalary_WhenHourly()
    {
        var job = new Job
        {
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            JobType = JobType.SpecificShift
        };

        var rate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

        Assert.Equal(30000m, rate);
    }

    [Fact]
    public void CalculateEquivalentHourlyRate_ShouldNormalizeShiftSalary_BasedOnShiftDuration()
    {
        var job = new Job
        {
            Salary = 160000m, // 160.000đ / ca 4 tiếng -> 40.000đ/giờ
            SalaryType = SalaryType.Shift,
            JobType = JobType.SpecificShift,
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    StartTime = TimeSpan.FromHours(8),
                    EndTime = TimeSpan.FromHours(12),
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))
                }
            }
        };

        var rate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

        Assert.Equal(40000m, rate);
    }

    [Fact]
    public void CalculateEquivalentHourlyRate_ShouldNormalizeDailySalary_BasedOnDailyHours()
    {
        var job = new Job
        {
            Salary = 320000m, // 320.000đ / ngày 8 tiếng -> 40.000đ/giờ
            SalaryType = SalaryType.Daily,
            JobType = JobType.SpecificShift,
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    StartTime = TimeSpan.FromHours(8),
                    EndTime = TimeSpan.FromHours(17), // 8:00 - 17:00 (9 tiếng)
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))
                }
            }
        };

        var rate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

        // 320.000 / 9 = ~35.556đ/giờ
        Assert.Equal(35556m, rate);
    }

    [Fact]
    public void CalculateEquivalentHourlyRate_ShouldNormalizeMonthlySalary_BasedOnRecurringWeeklyHours()
    {
        var job = new Job
        {
            Salary = 3000000m, // 3.000.000đ/tháng
            SalaryType = SalaryType.Monthly,
            JobType = JobType.RecurringParttime,
            RecurringShifts = new List<JobRecurringShift>
            {
                new()
                {
                    DaysOfWeek = "[1, 3, 5]", // 3 buổi/tuần (T2, T4, T6)
                    StartTime = TimeSpan.FromHours(8),
                    EndTime = TimeSpan.FromHours(12), // 4 tiếng/buổi -> 12 tiếng/tuần
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(2))
                }
            }
        };

        // 12h/tuần * 4.33 tuần/tháng = 51.96h/tháng
        // 3.000.000 / 51.96 = ~57.737đ/h
        var rate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

        Assert.True(rate >= 57000m && rate <= 58000m, $"Expected rate around 57.737đ/h but got {rate}");
    }

    [Fact]
    public void CalculateEquivalentHourlyRate_ShouldReturnSalary_WhenProjectSalary()
    {
        var job = new Job
        {
            Salary = 2500000m,
            SalaryType = SalaryType.Project,
            JobType = JobType.ProjectDeadline
        };

        var rate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);

        Assert.Equal(2500000m, rate);
    }

    [Theory]
    [InlineData(30000, SalaryType.Hourly, "30.000 VNĐ/giờ")]
    [InlineData(150000, SalaryType.Shift, "150.000 VNĐ/ca")]
    [InlineData(300000, SalaryType.Daily, "300.000 VNĐ/ngày")]
    [InlineData(5000000, SalaryType.Monthly, "5.000.000 VNĐ/tháng")]
    [InlineData(2000000, SalaryType.Project, "2.000.000 VNĐ/dự án")]
    public void FormatSalary_ShouldFormatWithCorrectVietnameseUnit(decimal salary, SalaryType salaryType, string expected)
    {
        var formatted = SalaryNormalizer.FormatSalary(salary, salaryType);
        Assert.Equal(expected, formatted);
    }
}
