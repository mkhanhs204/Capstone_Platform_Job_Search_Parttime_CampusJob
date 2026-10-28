using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;

public sealed class GetSystemLogReportValidator(IClock clock)
{
    public (DateOnly FromDate, DateOnly ToDate) Validate(GetSystemLogReportQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var today = VietnamAnalyticsCalendar.GetDate(clock.UtcNow);
        var to = query.ToDate ?? today;
        var from = query.FromDate ?? to.AddDays(-Math.Min(29, to.DayNumber));

        if (to > today)
            throw new AppException(ErrorCode.AnalyticsFutureDateInvalid);

        // Local midnight on DateOnly.MinValue cannot be represented in UTC+7.
        if (from == DateOnly.MinValue || to == DateOnly.MaxValue ||
            from > to || to.DayNumber - from.DayNumber >= 366)
            throw new AppException(ErrorCode.AnalyticsDateRangeInvalid);

        return (from, to);
    }
}
