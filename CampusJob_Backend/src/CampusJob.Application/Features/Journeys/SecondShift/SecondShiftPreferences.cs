using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Journeys.SecondShift;

/// <summary>Mức hợp của một việc với mong muốn đã khai. Chỉ dùng để xếp, không dùng để loại.</summary>
internal sealed record SecondShiftFit(bool IsMatch, double Score, IReadOnlyList<string> Reasons)
{
    public const string MatchGroup = "MATCH";
    public const string OtherGroup = "OTHER";

    public string Group => IsMatch ? MatchGroup : OtherGroup;
}

/// <summary>
/// Ngành và mức lương ứng viên mong muốn (BR-JNY-45 đến 47). Điểm dùng công thức matching hiện có
/// theo trọng số đã lưu, khoảng cách tính từ chỗ làm ca 1 và không xét lịch vì ca đã được lọc trước.
/// </summary>
internal sealed class SecondShiftPreferences
{
    private readonly MatchingScoreCalculator _calculator = new();
    private readonly JobSeekerPreference? _preference;
    private readonly IReadOnlySet<int> _categoryIds;
    private readonly decimal? _expectedSalary;

    private SecondShiftPreferences(JobSeekerPreference? preference, IReadOnlySet<int> categoryIds, decimal? expectedSalary)
    {
        _preference = preference;
        _categoryIds = categoryIds;
        _expectedSalary = expectedSalary;
    }

    /// <summary>Chưa khai cả ngành lẫn lương thì không có gì để so, trả về null.</summary>
    public static SecondShiftPreferences? From(
        JobSeekerPreference? preference, IReadOnlyList<JobSeekerPreferredCategory> categories)
    {
        var ids = categories.Select(x => x.CategoryId).ToHashSet();
        var expected = preference?.ExpectedSalaryMin is { } value && value > 0 ? value : (decimal?)null;
        return ids.Count == 0 && expected is null ? null : new SecondShiftPreferences(preference, ids, expected);
    }

    public SecondShiftFit Evaluate(Job job, GeoLocation firstJob)
    {
        var reasons = new List<string>(2);
        var hasCategories = _categoryIds.Count > 0;
        var sameCategory = hasCategories && _categoryIds.Contains(job.CategoryId);
        var hourly = SalaryNormalizer.CalculateEquivalentHourlyRate(job);
        var isMatch = true;

        if (hasCategories)
        {
            isMatch = sameCategory;
            reasons.Add(sameCategory ? "Đúng ngành bạn chọn" : "Khác ngành bạn chọn");
        }

        if (_expectedSalary is { } expected)
        {
            // Lương khoán theo dự án không quy đổi được ra giờ nên không coi là đạt.
            var comparable = job.SalaryType != SalaryType.Project && hourly > 0;
            var enough = comparable && hourly >= expected;
            isMatch &= enough;
            reasons.Add(enough ? "Đạt lương mong muốn"
                : comparable ? "Thấp hơn lương mong muốn"
                : "Chưa rõ lương theo giờ");
        }

        var maxDistanceKm = (double)(_preference?.MaxDistanceKm ?? 10m);
        var score = _calculator.Calculate(
            firstJob,
            new GeoLocation(job.Location.Y, job.Location.X),
            actualSalaryPerHour: hourly,
            expectedSalaryMin: _expectedSalary,
            isMatchingCategory: sameCategory,
            availabilityRatio: 1,
            weightDistance: (double)(_preference?.WeightDistance ?? 1m),
            weightSalary: (double)(_preference?.WeightSalary ?? 1m),
            weightCategory: (double)(_preference?.WeightCategory ?? 1m),
            weightSchedule: 0,
            maxDistanceKm: maxDistanceKm > 0 ? maxDistanceKm : 10,
            salaryType: job.SalaryType,
            originalSalary: job.Salary,
            hasPreferredCategories: hasCategories,
            hasConfiguredSchedule: false).TotalScore;

        return new SecondShiftFit(isMatch, score, reasons);
    }
}
