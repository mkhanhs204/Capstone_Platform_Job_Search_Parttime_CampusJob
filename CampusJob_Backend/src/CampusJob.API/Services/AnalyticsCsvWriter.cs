using System.Globalization;
using System.Text;
using CampusJob.Application.Features.Analytics.DTOs;

namespace CampusJob.API.Services;

public static class AnalyticsCsvWriter
{
    public static byte[] OperationalStatistics(OperationalStatisticsDto report)
    {
        var csv = new StringBuilder();
        Row(csv, "FromDate", "ToDate", "Role", "ActiveUsers", "NewUsers", "JobsPosted", "Applications",
            "CompletedApplications", "CompletionRate", "ReportsCreated", "Transactions", "PaidTransactions", "Revenue");
        Row(csv, report.Period.FromDate, report.Period.ToDate, report.Role ?? "ALL", report.ActiveUsers, report.NewUsers,
            report.JobsPosted, report.Applications, report.CompletedApplications, report.CompletionRate,
            report.ReportsCreated, report.Transactions, report.PaidTransactions, report.Revenue);
        Row(csv);
        Row(csv, "Date", "NewUsers", "JobsPosted", "Applications", "CompletedApplications", "ReportsCreated", "Transactions", "Revenue");
        foreach (var row in report.Activity)
            Row(csv, row.Date, row.NewUsers, row.JobsPosted, row.Applications, row.CompletedApplications,
                row.ReportsCreated, row.Transactions, row.Revenue);
        Row(csv);
        Row(csv, "ReportTargetType", "Count");
        foreach (var row in report.ReportDistribution) Row(csv, row.TargetType, row.Count);
        return Encode(csv);
    }

    public static byte[] JobPostingPerformance(JobPostingPerformanceDto report)
    {
        var csv = new StringBuilder();
        Row(csv, "FromDate", "ToDate", "ViewTrackingAvailable", "TotalJobs", "ExpiredJobs", "Applications",
            "SelectedApplications", "HiredApplications", "CompletedApplications", "HiringRate");
        Row(csv, report.Period.FromDate, report.Period.ToDate, report.ViewTrackingAvailable, report.TotalJobs,
            report.ExpiredJobs, report.Applications, report.SelectedApplications, report.HiredApplications,
            report.CompletedApplications, report.HiringRate);
        Row(csv);
        Row(csv, "JobId", "Title", "RecruiterId", "CompanyName", "CategoryId", "CategoryName", "Status", "IsHidden",
            "CreatedAtUtc", "ExpiredAtUtc", "Vacancies", "Views", "Applications", "SelectedApplications", "HiredApplications",
            "CompletedApplications", "HiringRate", "ViewToApplicationRate");
        foreach (var row in report.Jobs.Items)
            Row(csv, row.JobId, row.Title, row.RecruiterId, row.CompanyName, row.CategoryId, row.CategoryName, row.Status,
                row.IsHidden, row.CreatedAtUtc, row.ExpiredAtUtc, row.Vacancies, row.Views, row.Applications,
                row.SelectedApplications, row.HiredApplications, row.CompletedApplications, row.HiringRate, row.ViewToApplicationRate);
        return Encode(csv);
    }

    private static byte[] Encode(StringBuilder csv) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];

    private static void Row(StringBuilder csv, params object?[] values)
    {
        csv.AppendJoin(',', values.Select(value =>
        {
            var text = value switch
            {
                null => string.Empty,
                DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
                IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty
            };
            // Prevent spreadsheet formula execution in exported job titles and other text fields.
            if (text.TrimStart().StartsWith('=') || text.TrimStart().StartsWith('+') || text.TrimStart().StartsWith('-') ||
                text.TrimStart().StartsWith('@') || text.StartsWith('\t') || text.StartsWith('\r')) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }));
        csv.Append("\r\n");
    }
}
