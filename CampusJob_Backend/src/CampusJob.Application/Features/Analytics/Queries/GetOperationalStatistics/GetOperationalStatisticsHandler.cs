using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Services;

namespace CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;

public sealed class GetOperationalStatisticsHandler(AnalyticsAccessGuard access, AnalyticsQueryValidator validator,
    IAnalyticsAggregator aggregator, IAnalyticsRepository repository, IClock clock)
{
    public async Task<Result<OperationalStatisticsDto>> HandleAsync(GetOperationalStatisticsQuery query,
        CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(cancellationToken: cancellationToken);
        var period = validator.Validate(query);
        var role = validator.ValidateRole(query.Role);
        var activity = await aggregator.GetActivityAsync(period, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow);
        int NewUsers(DailyActivityDto row) => role switch
        {
            "JOBSEEKER" => row.NewJobSeekers,
            "RECRUITER" => row.NewRecruiters,
            _ => row.NewJobSeekers + row.NewRecruiters
        };
        return Result<OperationalStatisticsDto>.Success(new()
        {
            Period = period, GeneratedAtUtc = clock.UtcNow, Role = role,
            HistoricalDataAsOfUtc = activity.Where(row => row.Date < today).Select(row => (DateTime?)row.AggregatedAtUtc).Min(),
            ActiveUsers = await repository.GetActiveUsersAsync(role, period.EndUtcExclusive, cancellationToken),
            PreviousActiveUsers = await repository.GetActiveUsersAsync(role, period.StartUtc, cancellationToken),
            NewUsers = activity.Sum(NewUsers), JobsPosted = activity.Sum(row => row.JobsPosted),
            Applications = activity.Sum(row => row.Applications),
            CompletedApplications = activity.Sum(row => row.CompletedApplications),
            ReportsCreated = activity.Sum(row => row.ReportsCreated),
            Transactions = activity.Sum(row => row.Transactions), PaidTransactions = activity.Sum(row => row.PaidTransactions),
            Revenue = activity.Sum(row => row.Revenue),
            Activity = activity.Select(row => new ActivityTrendDto(row.Date, NewUsers(row), row.JobsPosted,
                row.Applications, row.CompletedApplications, row.ReportsCreated, row.Transactions, row.Revenue)).ToList(),
            ReportDistribution = [new("JOB", activity.Sum(row => row.JobReports)), new("POST", activity.Sum(row => row.PostReports)),
                new("COMMENT", activity.Sum(row => row.CommentReports)), new("USER", activity.Sum(row => row.UserReports)),
                new("APPLICATION", activity.Sum(row => row.ApplicationReports)), new("REVIEW", activity.Sum(row => row.ReviewReports))]
        });
    }
}
