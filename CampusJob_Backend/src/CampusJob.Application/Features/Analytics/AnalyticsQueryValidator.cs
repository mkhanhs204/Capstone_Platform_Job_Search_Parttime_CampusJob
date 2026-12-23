using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;

namespace CampusJob.Application.Features.Analytics;

public sealed class AnalyticsQueryValidator(IClock clock)
{
    public AnalyticsPeriod Validate(AnalyticsDateRangeQuery query)
    {
        var today = VietnamAnalyticsCalendar.GetDate(clock.UtcNow);
        var to = query.ToDate ?? today;
        var from = query.FromDate ?? to.AddDays(-Math.Min(29, to.DayNumber));
        if (to > today)
            throw new AppException(ErrorCode.AnalyticsFutureDateInvalid);
        if (from > to || to.DayNumber - from.DayNumber >= 366)
            throw new AppException(ErrorCode.AnalyticsDateRangeInvalid);
        return new(from, to);
    }

    public string? ValidateRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return null;
        var normalized = role.Trim().ToUpperInvariant();
        if (normalized is not ("JOBSEEKER" or "RECRUITER"))
            throw new AppException(ErrorCode.AnalyticsRoleInvalid);
        return normalized;
    }

    public AnalyticsPeriod Validate(GetJobPostingPerformanceQuery query)
    {
        var period = Validate((AnalyticsDateRangeQuery)query);
        if (query.PageNumber < 1 || query.PageSize is < 1 or > 100 ||
            ((long)query.PageNumber - 1) * query.PageSize > int.MaxValue)
            throw new AppException(ErrorCode.AnalyticsPaginationInvalid);
        if (query.CategoryId is <= 0)
            throw new AppException(ErrorCode.AnalyticsCategoryInvalid);
        if (query.RecruiterId is not null && (string.IsNullOrWhiteSpace(query.RecruiterId) || query.RecruiterId.Trim().Length > 50))
            throw new AppException(ErrorCode.AnalyticsRecruiterInvalid);
        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            throw new AppException(ErrorCode.AnalyticsJobStatusInvalid);
        if (!Enum.IsDefined(query.SortBy))
            throw new AppException(ErrorCode.AnalyticsSortInvalid);
        return period;
    }
}
