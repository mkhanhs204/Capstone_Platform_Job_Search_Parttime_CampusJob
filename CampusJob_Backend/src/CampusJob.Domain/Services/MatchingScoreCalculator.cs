using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Services;

public record ScoreExplanation(
    double TotalScore,          // Điểm tổng hợp từ 0.0 đến 1.0 (hoặc 0 - 100%)
    double DistanceScore,       // Điểm khoảng cách (1.0 = rất gần, 0.0 = xa)
    double SalaryScore,         // Điểm lương (1.0 = đạt hoặc vượt mong muốn)
    double CategoryScore,       // Điểm ngành nghề (1.0 = khớp ngành yêu thích)
    double ScheduleScore,       // Điểm lịch rảnh (1.0 = hoàn toàn không trùng lịch bận)
    List<string> Highlights,    // Các câu tóm tắt điểm nổi bật để hiển thị UI
    bool IsDistanceApplicable = true, // False nếu việc làm Online / thiếu tọa độ (W_distance = 0)
    bool IsScheduleApplicable = true, // False nếu việc làm Dự án linh hoạt theo deadline (W_schedule = 0)
    bool IsSalaryApplicable = true    // False nếu ứng viên chưa đặt lương kỳ vọng cho job theo giờ (W_salary = 0)
);

public class MatchingScoreCalculator
{
    private static readonly System.Globalization.CultureInfo ViCulture = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
    private const double DefaultWeightDistance = 0.40;
    private const double DefaultWeightSalary = 0.35;
    private const double DefaultWeightCategory = 0.25;

    /// <summary>
    /// Phương thức tương thích ngược với unit tests và phiên bản cũ
    /// </summary>
    public double CalculateScore(
        GeoLocation seekerLocation,
        GeoLocation jobLocation,
        decimal salaryPerHour,
        decimal preferredSalary,
        bool isMatchingCategory)
    {
        var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);
        var distanceScore = NormalizeDistance(distanceKm, 20.0);
        var salaryScore = NormalizeSalary(salaryPerHour, preferredSalary);
        var categoryScore = isMatchingCategory ? 1.0 : 0.0;

        return (distanceScore * DefaultWeightDistance) +
               (salaryScore * DefaultWeightSalary) +
               (categoryScore * DefaultWeightCategory);
    }

    /// <summary>
    /// Tính toán điểm phù hợp tổ hợp dựa trên trọng số cá nhân của ứng viên
    /// </summary>
    public ScoreExplanation Calculate(
        GeoLocation seekerLocation,
        GeoLocation jobLocation,
        decimal actualSalaryPerHour,
        decimal? expectedSalaryMin,
        bool isMatchingCategory,
        double availabilityRatio, // Tỷ lệ ca rảnh: từ 0.0 (trùng hết) đến 1.0 (rảnh 100%)
        double weightDistance = 1.0,
        double weightSalary = 1.0,
        double weightCategory = 1.0,
        double weightSchedule = 1.0,
        double maxDistanceKm = 10.0,
        SalaryType salaryType = SalaryType.Hourly,
        decimal? originalSalary = null,
        bool isRemote = false,
        bool isFlexibleSchedule = false,
        bool hasLocationInfo = true)
    {
        var highlights = new List<string>();

        // 1. Tính điểm Khoảng cách
        double distanceKm;
        double distanceScore;
        var hasApplicableDistance = !isRemote && hasLocationInfo;
        if (isRemote)
        {
            distanceKm = 0.0;
            distanceScore = 1.0;
            highlights.Add("Làm việc trực tuyến (Online)");
        }
        else if (!hasLocationInfo)
        {
            distanceKm = 0.0;
            distanceScore = 1.0;
        }
        else
        {
            distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);
            distanceScore = NormalizeDistance(distanceKm, maxDistanceKm);
            var distanceText = FormatDistanceVi(distanceKm);
            if (distanceKm <= 3.0)
                highlights.Add($"Gần bạn ({distanceText})");
            else if (distanceKm <= maxDistanceKm)
                highlights.Add($"Trong bán kính di chuyển ({distanceText})");
        }

        // 2. Tính điểm Mức lương (hỗ trợ quy đổi và giải thích theo đơn vị thực tế)
        double salaryScore;
        if (salaryType == SalaryType.Project)
        {
            var projSalary = originalSalary ?? actualSalaryPerHour;
            if (projSalary > 0)
            {
                // Thù lao trọn gói theo dự án không quy đổi trực tiếp ra đ/giờ để so với kỳ vọng,
                // nên gán mức điểm khá (0.85) thay vì mặc định 1.0 tuyệt đối.
                salaryScore = 0.85;
                highlights.Add($"Thù lao dự án trọn gói {projSalary.ToString("N0", ViCulture)}đ");
            }
            else
            {
                // Dự án "Thỏa thuận" không có mức lương cụ thể -> điểm trung tính 0.7
                salaryScore = 0.7;
            }
        }
        else
        {
            salaryScore = NormalizeSalary(actualSalaryPerHour, expectedSalaryMin);
            if (expectedSalaryMin.HasValue && actualSalaryPerHour >= expectedSalaryMin.Value)
            {
                var diff = actualSalaryPerHour - expectedSalaryMin.Value;
                if (salaryType == SalaryType.Hourly)
                {
                    if (diff > 0)
                        highlights.Add($"Lương cao hơn mong muốn +{diff.ToString("N0", ViCulture)}đ/h");
                    else
                        highlights.Add("Đạt mức lương kỳ vọng");
                }
                else
                {
                    var origSalary = originalSalary ?? actualSalaryPerHour;
                    var unitText = salaryType switch
                    {
                        SalaryType.Shift => "ca",
                        SalaryType.Daily => "ngày",
                        SalaryType.Monthly => "tháng",
                        _ => "giờ"
                    };
                    if (diff > 0)
                        highlights.Add($"Lương quy đổi ~{actualSalaryPerHour.ToString("N0", ViCulture)}đ/h (+{diff.ToString("N0", ViCulture)}đ/h so với kỳ vọng, {origSalary.ToString("N0", ViCulture)}đ/{unitText})");
                    else
                        highlights.Add($"Lương quy đổi ~{actualSalaryPerHour.ToString("N0", ViCulture)}đ/h đạt kỳ vọng ({origSalary.ToString("N0", ViCulture)}đ/{unitText})");
                }
            }
        }

        // 3. Tính điểm Ngành nghề
        var categoryScore = isMatchingCategory ? 1.0 : 0.0;
        if (isMatchingCategory)
        {
            highlights.Add("Đúng ngành nghề yêu thích");
        }

        // 4. Điểm Lịch rảnh
        var scheduleScore = Math.Clamp(availabilityRatio, 0.0, 1.0);
        if (isFlexibleSchedule)
            highlights.Add("Thời gian linh hoạt theo deadline");
        else if (scheduleScore >= 0.99)
            highlights.Add("Khớp 100% lịch rảnh của bạn");
        else if (scheduleScore >= 0.70)
            highlights.Add("Khớp phần lớn thời gian rảnh");

        // 5. Tính điểm trung bình có trọng số theo Dynamic Weight Re-normalization:
        // Loại bỏ hoàn toàn tiêu chí không áp dụng (Remote hoặc thiếu tọa độ -> bỏ khoảng cách;
        // ProjectDeadline -> bỏ lịch cố định; không đặt lương kỳ vọng -> bỏ tiêu chí lương)
        // khỏi cả tử số và mẫu số để tránh bơm điểm ảo (score inflation).
        var hasApplicableSalary = salaryType == SalaryType.Project || (expectedSalaryMin.HasValue && expectedSalaryMin.Value > 0);
        var effectiveWeightDistance = hasApplicableDistance ? Math.Max(0.0, weightDistance) : 0.0;
        var effectiveWeightSchedule = isFlexibleSchedule ? 0.0 : Math.Max(0.0, weightSchedule);
        var effectiveWeightSalary = hasApplicableSalary ? Math.Max(0.0, weightSalary) : 0.0;
        var effectiveWeightCategory = Math.Max(0.0, weightCategory);

        var totalWeight = effectiveWeightDistance + effectiveWeightSalary + effectiveWeightCategory + effectiveWeightSchedule;
        if (totalWeight <= 0)
        {
            // Edge case: người dùng chỉ đặt trọng số > 0 cho tiêu chí không áp dụng ở job này
            // -> fallback sang trọng số đều 1.0 cho các tiêu chí còn lại có nghĩa (tối thiểu ngành nghề)
            effectiveWeightDistance = hasApplicableDistance ? 1.0 : 0.0;
            effectiveWeightSchedule = isFlexibleSchedule ? 0.0 : 1.0;
            effectiveWeightSalary = hasApplicableSalary ? 1.0 : 0.0;
            effectiveWeightCategory = 1.0;
            totalWeight = effectiveWeightDistance + effectiveWeightSalary + effectiveWeightCategory + effectiveWeightSchedule;
        }

        var weightedSum = (distanceScore * effectiveWeightDistance) +
                          (salaryScore * effectiveWeightSalary) +
                          (categoryScore * effectiveWeightCategory) +
                          (scheduleScore * effectiveWeightSchedule);

        var finalScore = Math.Round(weightedSum / totalWeight, 4);

        return new ScoreExplanation(
            TotalScore: finalScore,
            DistanceScore: Math.Round(distanceScore, 2),
            SalaryScore: Math.Round(salaryScore, 2),
            CategoryScore: Math.Round(categoryScore, 2),
            ScheduleScore: Math.Round(scheduleScore, 2),
            Highlights: highlights,
            IsDistanceApplicable: hasApplicableDistance,
            IsScheduleApplicable: !isFlexibleSchedule,
            IsSalaryApplicable: hasApplicableSalary
        );
    }

    public static string FormatDistanceVi(double distanceKm)
    {
        if (distanceKm < 0) distanceKm = 0;
        if (distanceKm < 1.0)
        {
            if (distanceKm <= 0) return "0 m";
            var meters = (int)(Math.Round(distanceKm * 100.0, MidpointRounding.AwayFromZero) * 10);
            if (meters >= 1000) return "1.0 km";
            if (meters < 10) meters = 10;
            return $"{meters} m";
        }
        return $"{distanceKm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} km";
    }

    private static double NormalizeDistance(double distanceKm, double maxDistanceKm)
    {
        if (maxDistanceKm <= 0) maxDistanceKm = 10.0;
        if (distanceKm <= 0) return 1.0;
        if (distanceKm >= maxDistanceKm) return 0.0;
        // Điểm giảm tuyến tính từ 1.0 về 0.0 theo khoảng cách
        return (maxDistanceKm - distanceKm) / maxDistanceKm;
    }

    private static double NormalizeSalary(decimal actual, decimal? expectedMin)
    {
        if (!expectedMin.HasValue || expectedMin.Value <= 0) return 1.0;
        var ratio = (double)(actual / expectedMin.Value);
        // Nếu thực tế >= mong muốn thì đạt tối đa 1.0
        return Math.Clamp(ratio, 0.0, 1.0);
    }
}
