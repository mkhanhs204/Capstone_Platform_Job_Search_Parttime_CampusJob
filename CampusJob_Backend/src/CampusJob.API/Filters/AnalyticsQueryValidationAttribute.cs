using CampusJob.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CampusJob.API.Filters;

/// <summary>Send query binding errors through the same AppException middleware as application validation.</summary>
public sealed class AnalyticsQueryValidationAttribute : ActionFilterAttribute
{
    // ApiController's automatic ModelStateInvalidFilter runs at -2000.
    public AnalyticsQueryValidationAttribute() => Order = -2001;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ModelState.IsValid) return;

        var field = context.ModelState.Where(entry => entry.Value?.Errors.Count > 0)
            .Select(entry => entry.Key).OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
        var errorCode = field?.Split('.').LastOrDefault()?.ToUpperInvariant() switch
        {
            "FROM" or "TO" or "FROMDATE" or "TODATE" => ErrorCode.AnalyticsDateRangeInvalid,
            "ROLE" => ErrorCode.AnalyticsRoleInvalid,
            "PAGENUMBER" or "PAGESIZE" => ErrorCode.AnalyticsPaginationInvalid,
            "CATEGORYID" => ErrorCode.AnalyticsCategoryInvalid,
            "RECRUITERID" => ErrorCode.AnalyticsRecruiterInvalid,
            "STATUS" => ErrorCode.AnalyticsJobStatusInvalid,
            "SORTBY" => ErrorCode.AnalyticsSortInvalid,
            _ => ErrorCode.AnalyticsQueryInvalid
        };
        throw new AppException(errorCode);
    }
}
