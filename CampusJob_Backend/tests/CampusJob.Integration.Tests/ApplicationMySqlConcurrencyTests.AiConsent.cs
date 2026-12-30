using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task AiScreening_OnlyClaimsAndCountsConsentedApplicationsOnMySql()
    {
        var a = await database.SeedAsync();
        long consented, refused, legacyExpired;
        await using (var seed = database.Context())
            consented = (await Apply(seed, a).HandleAsync(new(a.FirstShift, AiScreeningConsent: true))).Value;
        await using (var seed = database.Context())
            refused = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift))).Value;
        await using (var seed = database.Context())
            legacyExpired = (await Apply(seed, a).HandleAsync(new(a.AdjacentShift))).Value;

        var now = ApplicationMySqlTestDatabase.Now.AddHours(1);
        await using (var context = database.Context())
        {
            // Queued before consent existed, once untouched and once abandoned by a crashed worker.
            context.AiScreeningTasks.AddRange(
                new AiScreeningTask { ApplicationId = refused, Status = AiScreeningTaskStatus.Pending },
                new AiScreeningTask
                {
                    ApplicationId = legacyExpired, Status = AiScreeningTaskStatus.Processing, LockedUntil = now.AddMinutes(-5)
                });
            await context.SaveChangesAsync();
        }

        await using (var context = database.Context())
        {
            var (items, total) = await new ApplicationRepository(context).GetJobCandidatesPagedAsync(
                jobId: a.JobId, jobTimeSlotId: null, status: null, keyword: null, matchedCriterionIds: null,
                matchAllCriteria: false, aiScreeningStatus: AiScreeningTaskStatus.Pending, pageNumber: 1, pageSize: 20,
                cancellationToken: default, jobRecurringShiftId: null, requiredCriterionIds: null);
            Assert.Equal(1, total);
            Assert.Equal(consented, Assert.Single(items).Id);
        }

        await using (var context = database.Context())
        {
            var claimed = await new ApplicationRepository(context).ClaimEligibleAiScreeningTasksAsync(
                "worker", now, TimeSpan.FromMinutes(2), 10_000);
            var own = claimed.Select(task => task.ApplicationId).Intersect([consented, refused, legacyExpired]);
            Assert.Equal([consented], own);
        }

        await using (var context = database.Context())
        {
            var task = await context.AiScreeningTasks.SingleAsync(item => item.ApplicationId == consented);
            task.Status = AiScreeningTaskStatus.ManualReview;
            await context.SaveChangesAsync();
        }

        await using var check = database.Context();
        Assert.Equal(AiScreeningTaskStatus.ManualReview,
            (await check.AiScreeningTasks.AsNoTracking().SingleAsync(item => item.ApplicationId == consented)).Status);
        var saved = await check.Applications.AsNoTracking().SingleAsync(item => item.Id == consented);
        Assert.Equal((ApplicationMySqlTestDatabase.Now, "2026-12"), (saved.AiConsentAtUtc, saved.AiConsentVersion));
    }

    [ApplicationMySqlFact]
    public async Task CandidateScoreSortAndRequiredFilter_SkipCriteriaLeftToTheRecruiterOnMySql()
    {
        var a = await database.SeedAsync();
        long strong, weak;
        await using (var seed = database.Context())
            strong = (await Apply(seed, a).HandleAsync(new(a.FirstShift, AiScreeningConsent: true))).Value;
        await using (var seed = database.Context())
            weak = (await Apply(seed, a).HandleAsync(new(a.AdjacentShift, AiScreeningConsent: true))).Value;

        long skill, gender;
        await using (var context = database.Context())
        {
            var criteria = new[]
            {
                new JobCandidateCriterion { JobId = a.JobId, CriterionName = "Kỹ năng", CriterionValue = "Pha chế", IsRequired = false },
                new JobCandidateCriterion { JobId = a.JobId, CriterionName = "Giới tính", CriterionValue = "Nữ", IsRequired = true }
            };
            context.AddRange(criteria);
            await context.SaveChangesAsync();
            (skill, gender) = (criteria[0].Id, criteria[1].Id);
        }

        await using (var context = database.Context())
        {
            var all = await context.JobCandidateCriteria.Where(c => c.JobId == a.JobId).Select(c => c.Id).ToListAsync();
            foreach (var application in new[] { strong, weak })
            {
                context.ApplicationCriteriaResults.AddRange(all.Select(id => new ApplicationCriteriaResult
                {
                    ApplicationId = application,
                    CriterionId = id,
                    // An old result that failed the gender rule must no longer push the strong applicant down.
                    MatchStatus = (id == gender) == (application == strong) ? CriteriaMatchStatus.NoMatch : CriteriaMatchStatus.Match,
                    MatchPercentage = id == gender
                        ? application == strong ? 0m : 100m
                        : application == strong ? 90m : 40m
                }));
                var task = await context.AiScreeningTasks.SingleOrDefaultAsync(t => t.ApplicationId == application);
                if (task is null)
                    context.AiScreeningTasks.Add(task = new AiScreeningTask { ApplicationId = application });
                task.Status = AiScreeningTaskStatus.Completed;
            }
            await context.SaveChangesAsync();
        }

        await using var check = database.Context();
        var (items, total) = await new ApplicationRepository(check).GetJobCandidatesPagedAsync(
            jobId: a.JobId, jobTimeSlotId: null, status: null, keyword: null, matchedCriterionIds: null,
            matchAllCriteria: false, aiScreeningStatus: null, pageNumber: 1, pageSize: 20, cancellationToken: default,
            jobRecurringShiftId: null, requiredCriterionIds: null, sort: RecruiterCandidateSort.AiScore,
            scoringSettings: new CandidateScoringSettings { EnforceRequiredCriteria = true },
            generalCriterionIds: [], unscoredCriterionIds: [gender]);

        Assert.Equal(2, total);
        Assert.Equal([strong, weak], items.Select(item => item.Id));
        Assert.NotEqual(skill, gender);

        var recruiterId = (await check.Jobs.AsNoTracking().SingleAsync(job => job.Id == a.JobId)).RecruiterId;
        var recent = (await new AnalyticsRepository(check).GetRecruiterDashboardAsync(recruiterId)).RecentPendingCandidates;
        var scored = await check.JobCandidateCriteria.CountAsync(c => c.JobId == a.JobId && c.Id != gender);
        Assert.All(recent, candidate => Assert.Equal(scored, candidate.TotalCriteriaCount));
        // The weak applicant only "matched" the gender rule, which no longer counts.
        Assert.Equal(0, recent.Single(candidate => candidate.ApplicationId == weak).MatchedCriteriaCount);
    }
}
