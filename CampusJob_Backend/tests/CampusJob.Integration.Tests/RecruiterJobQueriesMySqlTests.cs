using System.Data;
using System.Data.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Integration.Tests;

public sealed class RecruiterJobQueriesMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    [Theory]
    [InlineData(RecruiterCandidateSort.AiScore, "`match_percentage`", "DESC")]
    [InlineData(RecruiterCandidateSort.Newest, "`applied_at`", "DESC")]
    [InlineData(RecruiterCandidateSort.Oldest, "`applied_at`", "`id`")]
    [InlineData(RecruiterCandidateSort.Rating, "AVG(", "DESC")]
    [InlineData(RecruiterCandidateSort.Completed, "COUNT(", "DESC")]
    public async Task SortsCandidatePagesInMySql(RecruiterCandidateSort sort, string orderColumn, string orderSuffix)
    {
        var commands = new CaptureCommands();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), commands)
            .Options;
        await using var context = new CampusJobDbContext(options);
        var repository = new ApplicationRepository(context);

        await Assert.ThrowsAsync<PageSqlCapturedException>(() => repository.GetJobCandidatesPagedAsync(
            1, null, null, null, null, false, null, 2, 1, default, null, null, sort));

        Assert.Equal(2, commands.Sql.Count);
        var pageSql = commands.Sql[1];
        var orderStart = pageSql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
        var limitStart = pageSql.IndexOf("LIMIT", StringComparison.OrdinalIgnoreCase);
        Assert.True(orderStart >= 0 && orderStart < limitStart, pageSql);
        var orderClause = pageSql[orderStart..limitStart];
        Assert.Contains(orderColumn, orderClause, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(orderSuffix, orderClause, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("APPLY", pageSql, StringComparison.OrdinalIgnoreCase);
        if (sort == RecruiterCandidateSort.AiScore)
        {
            Assert.Contains("SUM(", orderClause, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("`is_required`", orderClause, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralCriterionThresholdTranslatesInFiltersAndAiScoreGate(bool matchAllCriteria)
    {
        var commands = new CaptureCommands();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), commands)
            .Options;
        await using var context = new CampusJobDbContext(options);
        var repository = new ApplicationRepository(context);

        await Assert.ThrowsAsync<PageSqlCapturedException>(() => repository.GetJobCandidatesPagedAsync(
            1, null, null, null, [101, 102], matchAllCriteria, null, 2, 1, default, null, [101],
            RecruiterCandidateSort.AiScore, new CandidateScoringSettings(GeneralCriterionPassThreshold: 10), [101]));

        Assert.Equal(2, commands.Sql.Count);
        var countSql = commands.Sql[0];
        var pageSql = commands.Sql[1];
        Assert.StartsWith("SELECT COUNT(*)", countSql);
        Assert.Contains("`match_percentage` >=", countSql);
        Assert.Contains("`match_percentage` IS NOT NULL", countSql);
        var orderStart = pageSql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
        var limitStart = pageSql.IndexOf("LIMIT", StringComparison.OrdinalIgnoreCase);
        Assert.True(orderStart >= 0 && orderStart < limitStart, pageSql);
        Assert.Contains("`match_percentage` >=", pageSql[orderStart..limitStart]);
        Assert.Contains("`is_required`", pageSql[orderStart..limitStart]);
    }

    [ApplicationMySqlFact]
    public async Task RanksCandidatesByWeightedAiPercentageBeforePaging()
    {
        var scenario = await database.SeedAsync();
        var otherSeeker = await database.SeedAsync();
        await using var context = database.Context();
        var criterion = await context.JobCandidateCriteria.SingleAsync(item => item.JobId == scenario.JobId);
        criterion.IsRequired = true;
        var preferred = new JobCandidateCriterion
        {
            JobId = scenario.JobId,
            CriterionName = "Preferred skill",
            CriterionValue = "Experience"
        };
        context.JobCandidateCriteria.Add(preferred);
        await context.SaveChangesAsync();

        CampusJob.Domain.Entities.Application AddCandidate(string owner, long shift, int hoursAfterNow,
            AiScreeningTaskStatus screeningStatus, decimal requiredPercentage, decimal preferredPercentage,
            CriteriaMatchStatus requiredStatus = CriteriaMatchStatus.Match)
        {
            var application = new CampusJob.Domain.Entities.Application
            {
                JobId = scenario.JobId,
                JobTimeSlotId = shift,
                JobSeekerId = owner,
                AppliedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(hoursAfterNow),
                AiScreeningTask = new AiScreeningTask { Status = screeningStatus },
                ApplicationCriteriaResults =
                [
                    new ApplicationCriteriaResult
                    {
                        CriterionId = criterion.Id,
                        MatchStatus = requiredStatus,
                        MatchPercentage = requiredPercentage
                    },
                    new ApplicationCriteriaResult
                    {
                        CriterionId = preferred.Id,
                        MatchStatus = CriteriaMatchStatus.Match,
                        MatchPercentage = preferredPercentage
                    }
                ]
            };
            context.Applications.Add(application);
            return application;
        }

        var top = AddCandidate(scenario.Owner, scenario.FirstShift, 0, AiScreeningTaskStatus.Completed, 94m, 60m);
        var second = AddCandidate(otherSeeker.Owner, scenario.FirstShift, 1, AiScreeningTaskStatus.Completed, 70m, 98m);
        var pending = AddCandidate(scenario.Owner, scenario.AdjacentShift, 2, AiScreeningTaskStatus.Pending, 100m, 100m);
        var requiredFailure = AddCandidate(otherSeeker.Owner, scenario.AdjacentShift, 3,
            AiScreeningTaskStatus.Completed, 79m, 100m, CriteriaMatchStatus.NoMatch);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var repository = new ApplicationRepository(context);
        foreach (var (page, expectedId) in new[] { (1, top.Id), (2, second.Id), (3, requiredFailure.Id), (4, pending.Id) })
        {
            var (items, total) = await repository.GetJobCandidatesPagedAsync(scenario.JobId, null, null, null, page, 1);
            Assert.Equal(4, total);
            Assert.Equal(expectedId, Assert.Single(items).Id);
        }
    }

    [ApplicationMySqlFact]
    public async Task AppliesGeneralCriterionThresholdBeforeFilteringAndSortingCandidatePages()
    {
        var scenario = await database.SeedAsync();
        var otherSeeker = await database.SeedAsync();
        await using var context = database.Context();
        var general = await context.JobCandidateCriteria.SingleAsync(item => item.JobId == scenario.JobId);
        general.IsRequired = true;
        var specialized = new JobCandidateCriterion
        {
            JobId = scenario.JobId,
            CriterionName = "Tiếng Anh",
            CriterionValue = "IELTS"
        };
        context.JobCandidateCriteria.Add(specialized);
        await context.SaveChangesAsync();

        CampusJob.Domain.Entities.Application AddCandidate(string owner, long shift, int hoursAfterNow,
            CriteriaMatchStatus generalStatus, decimal? generalPercentage, CriteriaMatchStatus specializedStatus,
            decimal specializedPercentage)
        {
            var application = new CampusJob.Domain.Entities.Application
            {
                JobId = scenario.JobId,
                JobTimeSlotId = shift,
                JobSeekerId = owner,
                AppliedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(hoursAfterNow),
                AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed },
                ApplicationCriteriaResults =
                [
                    new ApplicationCriteriaResult
                    {
                        CriterionId = general.Id,
                        MatchStatus = generalStatus,
                        MatchPercentage = generalPercentage
                    },
                    new ApplicationCriteriaResult
                    {
                        CriterionId = specialized.Id,
                        MatchStatus = specializedStatus,
                        MatchPercentage = specializedPercentage
                    }
                ]
            };
            context.Applications.Add(application);
            return application;
        }

        var passing = AddCandidate(scenario.Owner, scenario.FirstShift, 0,
            CriteriaMatchStatus.NoMatch, 50m, CriteriaMatchStatus.Match, 100m);
        var failing = AddCandidate(otherSeeker.Owner, scenario.FirstShift, 1,
            CriteriaMatchStatus.Match, 9m, CriteriaMatchStatus.Match, 100m);
        var unknown = AddCandidate(scenario.Owner, scenario.AdjacentShift, 2,
            CriteriaMatchStatus.Unknown, 0m, CriteriaMatchStatus.NoMatch, 80m);
        var legacy = AddCandidate(otherSeeker.Owner, scenario.AdjacentShift, 3,
            CriteriaMatchStatus.Match, null, CriteriaMatchStatus.NoMatch, 50m);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var repository = new ApplicationRepository(context);
        var settings = new CandidateScoringSettings(GeneralCriterionPassThreshold: 10);
        Task<(IReadOnlyList<CampusJob.Domain.Entities.Application> Items, int TotalCount)> QueryAsync(
            int page, int size, IReadOnlyCollection<long>? matches = null, bool matchAll = false,
            IReadOnlyCollection<long>? required = null) =>
            repository.GetJobCandidatesPagedAsync(scenario.JobId, null, null, null, matches, matchAll, null, page, size,
                default, null, required, RecruiterCandidateSort.AiScore, settings, [general.Id]);

        foreach (var (page, expectedId) in new[] { (1, legacy.Id), (2, passing.Id), (3, unknown.Id), (4, failing.Id) })
        {
            var (items, total) = await QueryAsync(page, 1);
            Assert.Equal(4, total);
            Assert.Equal(expectedId, Assert.Single(items).Id);
        }

        var onlyRequired = await QueryAsync(1, 10, required: [general.Id]);
        Assert.Equal(2, onlyRequired.TotalCount);
        Assert.Equal(new[] { legacy.Id, passing.Id }, onlyRequired.Items.Select(item => item.Id));
        var and = await QueryAsync(1, 10, [general.Id, specialized.Id], matchAll: true);
        Assert.Equal(passing.Id, Assert.Single(and.Items).Id);
        var or = await QueryAsync(1, 10, [general.Id, specialized.Id]);
        Assert.Equal(3, or.TotalCount);
        Assert.Equal(new[] { legacy.Id, passing.Id, failing.Id }, or.Items.Select(item => item.Id));
    }

    [ApplicationMySqlFact]
    public async Task FiltersByModerationBeforeCountingAndPaging()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        var approved = await context.Jobs.SingleAsync(job => job.Id == scenario.JobId);
        approved.CreatedAtUtc = ApplicationMySqlTestDatabase.Now;
        approved.AiModerationStatus = JobAiModerationStatus.Flagged;
        approved.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        var pending = new Job
        {
            RecruiterId = approved.RecruiterId,
            CategoryId = approved.CategoryId,
            Location = approved.Location,
            Title = "Older pending job",
            Salary = 30_000m,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Flagged,
            ManagerModerationStatus = JobManagerModerationStatus.Pending,
            CreatedAtUtc = approved.CreatedAtUtc.AddDays(-1)
        };
        context.Jobs.Add(pending);
        await context.SaveChangesAsync();

        var repository = new JobRepository(context);
        var (items, total) = await repository.GetRecruiterJobsPagedAsync(approved.RecruiterId,
            null, null, null, null, RecruiterJobModerationFilter.Pending, false, 1, 1);
        Assert.Equal(1, total);
        Assert.Equal(pending.Id, Assert.Single(items).Id);

        var (publicJobs, publicCount) = await repository.GetRecruiterJobsPagedAsync(approved.RecruiterId,
            null, JobStatus.Open, null, null, null, true, 1, 1);
        Assert.Equal(1, publicCount);
        Assert.Equal(approved.Id, Assert.Single(publicJobs).Id);
    }

    [ApplicationMySqlFact]
    public async Task ExpiresAfterTheActualLastShiftInVietnamTime()
    {
        var specificScenario = await database.SeedAsync();
        var recurringScenario = await database.SeedAsync();
        await using var context = database.Context();
        var specific = await context.Jobs.Include(job => job.JobTimeSlots)
            .SingleAsync(job => job.Id == specificScenario.JobId);
        var recurring = await context.Jobs.SingleAsync(job => job.Id == recurringScenario.JobId);
        var wednesday = new DateOnly(2026, 11, 18);
        foreach (var shift in specific.JobTimeSlots)
        {
            shift.WorkDate = wednesday;
            shift.StartTime = TimeSpan.FromHours(22);
            shift.EndTime = TimeSpan.FromHours(2);
        }
        recurring.JobType = JobType.RecurringParttime;
        recurring.RecurringShifts.Add(new JobRecurringShift
        {
            ShiftName = "Wednesday night",
            DaysOfWeek = "[3]",
            StartDate = wednesday.AddDays(-2),
            EndDate = wednesday.AddDays(2),
            StartTime = TimeSpan.FromHours(22),
            EndTime = TimeSpan.FromHours(2),
            Vacancies = 1
        });
        await context.SaveChangesAsync();

        var repository = new JobRepository(context);
        var endUtc = new DateTime(2026, 11, 18, 19, 0, 0, DateTimeKind.Utc);
        var before = await repository.GetOverdueOpenJobsAsync(endUtc.AddSeconds(-1));
        Assert.DoesNotContain(before, job => job.Id == specific.Id || job.Id == recurring.Id);
        var atEnd = await repository.GetOverdueOpenJobsAsync(endUtc);
        Assert.Contains(atEnd, job => job.Id == specific.Id);
        Assert.Contains(atEnd, job => job.Id == recurring.Id);
    }

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureCommands : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sql.Add(command.CommandText);
            if (Sql.Count > 1)
                throw new PageSqlCapturedException();

            var table = new DataTable();
            table.Columns.Add("id", typeof(int));
            table.Rows.Add(0);

            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }

    private sealed class PageSqlCapturedException : Exception;
}
