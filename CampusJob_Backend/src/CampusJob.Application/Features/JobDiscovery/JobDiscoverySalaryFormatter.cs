using System.Globalization;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobDiscovery;

public static class JobDiscoverySalaryFormatter
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static string FormatCompact(decimal? salary, SalaryType salaryType)
    {
        if (!salary.HasValue || salary.Value <= 0)
            return "Thỏa thuận";

        var amount = FormatCompactAmount(salary.Value);
        var unit = salaryType switch
        {
            SalaryType.Hourly => "giờ",
            SalaryType.Shift => "ca",
            SalaryType.Daily => "ngày",
            SalaryType.Monthly => "tháng",
            SalaryType.Project => "dự án",
            _ => "giờ"
        };

        return $"{amount}/{unit}";
    }

    public static string FormatCompactAmount(decimal amount)
    {
        if (amount >= 1_000_000m)
        {
            var millions = amount / 1_000_000m;
            return millions % 1m == 0
                ? $"{millions:0}tr"
                : $"{Math.Round(millions, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')}tr";
        }

        if (amount >= 1_000m)
        {
            var thousands = amount / 1_000m;
            return thousands % 1m == 0
                ? $"{thousands:0}K"
                : $"{Math.Round(thousands, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')}K";
        }

        return $"{amount.ToString("N0", ViCulture)}đ";
    }
}
