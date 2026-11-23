using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class FeaturedJobScoringWorkerTests
{
    private sealed class TestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }

    private static DbContextOptions<CampusJobDbContext> CreateInMemoryOptions()
        => new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Theory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task ScoreAvailabilityTracksAllJobTypesAndCompletedReservations(JobType type)
    {
        await using var context = new TestDbContext(CreateInMemoryOptions());
        var now = DateTime.UtcNow;
        var date = DateOnly.FromDateTime(now.AddDays(2));
        var job = new Job { Id=101,JobType=type,Status=JobStatus.Open,AiModerationStatus=JobAiModerationStatus.Flagged,
            ManagerModerationStatus=JobManagerModerationStatus.Approved,Vacancies=1,Deadline=now.AddDays(10),
            RecruiterId="score-recruiter",Recruiter=new(){Id="score-recruiter",IsVerified=true},CategoryId=1,
            Category=new(){Id=1,Name="Score category"},Salary=30000m,Urgent=true,ViewCount=7,CreatedAtUtc=now.AddDays(-1) };
        if(type==JobType.SpecificShift)job.JobTimeSlots.Add(new(){Id=11,JobId=101,WorkDate=date,StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1});
        if(type==JobType.RecurringParttime)job.RecurringShifts.Add(new(){Id=12,JobId=101,StartDate=date,EndDate=date.AddDays(7),DaysOfWeek="[1,2,3,4,5,6,7]",StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1});
        context.Jobs.Add(job);await context.SaveChangesAsync();
        var repository = new JobRepository(context);
        var available = Assert.Single(await repository.GetFeaturedScoreInputsAsync(now,100,1));
        Assert.True(available.HasAvailableShift);Assert.True(available.RecruiterIsVerified);
        Assert.True(available.Urgent);Assert.Equal(7,available.ViewCount);Assert.Equal(0,available.ValidApplicationCount);
        var completed = new CampusJob.Domain.Entities.Application { Id=20,JobId=101,Job=job,JobSeekerId="completed-owner",
            JobTimeSlotId=type==JobType.SpecificShift?11:null,JobRecurringShiftId=type==JobType.RecurringParttime?12:null };
        completed.MoveToTestStatus(ApplicationStatus.Completed);context.Applications.Add(completed);await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var full = Assert.Single(await repository.GetFeaturedScoreInputsAsync(now,100,1));
        Assert.False(full.HasAvailableShift);Assert.Equal(1,full.ValidApplicationCount);
        Assert.True(full.Urgent);Assert.Equal(7,full.ViewCount);Assert.True(full.RecruiterIsVerified);
        Assert.Empty(await repository.GetFeaturedScoreInputsAsync(now,101,1));
    }

    [Fact]
    public async Task RunOnceAsync_ComputesFeaturedScores_ResetsIneligible_AndSupportsViewCountAndDiversity()
    {
        var dbOptions = CreateInMemoryOptions();
        var nowUtc = DateTime.UtcNow;
        var tomorrow = DateOnly.FromDateTime(nowUtc.AddDays(1));

        await using var seedDb = new TestDbContext(dbOptions);
        seedDb.Categories.Add(new Category { Id = 1, Name = "F&B" });
        seedDb.Roles.Add(new Role { Id = 4, Name = "RECRUITER" });
        seedDb.Users.AddRange(
            new User { Id = "rec-a", Username = "reca", Email = "reca@test.vn", RoleId = 4, AccountStatus = AccountStatus.Active },
            new User { Id = "rec-b", Username = "recb", Email = "recb@test.vn", RoleId = 4, AccountStatus = AccountStatus.Active });
        seedDb.Recruiters.AddRange(
            new Recruiter { Id = "rec-a", CompanyName = "Cafe A", CompanyAddress = "HN", IsVerified = true },
            new Recruiter { Id = "rec-b", CompanyName = "Cafe B", CompanyAddress = "HN", IsVerified = false });

        seedDb.Jobs.AddRange(
            new Job
            {
                Id = 1,
                RecruiterId = "rec-a",
                CategoryId = 1,
                Title = "Job A1 Urgent",
                Description = "Desc",
                Address = "HN",
                Salary = 50000m,
                Urgent = true,
                Status = JobStatus.Open,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Approved,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                ViewCount = 10,
                CreatedAtUtc = nowUtc.AddHours(-2)
            },
            new Job
            {
                Id = 2,
                RecruiterId = "rec-a",
                CategoryId = 1,
                Title = "Job A2",
                Description = "Desc",
                Address = "HN",
                Salary = 45000m,
                Urgent = false,
                Status = JobStatus.Open,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Approved,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                ViewCount = 5,
                CreatedAtUtc = nowUtc.AddHours(-5)
            },
            new Job
            {
                Id = 3,
                RecruiterId = "rec-a",
                CategoryId = 1,
                Title = "Job A3",
                Description = "Desc",
                Address = "HN",
                Salary = 40000m,
                Urgent = false,
                Status = JobStatus.Open,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Approved,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                ViewCount = 1,
                CreatedAtUtc = nowUtc.AddHours(-20)
            },
            new Job
            {
                Id = 4,
                RecruiterId = "rec-b",
                CategoryId = 1,
                Title = "Job B1",
                Description = "Desc",
                Address = "HN",
                Salary = 42000m,
                Urgent = false,
                Status = JobStatus.Open,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Approved,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                ViewCount = 2,
                CreatedAtUtc = nowUtc.AddHours(-10)
            },
            new Job
            {
                Id = 5,
                RecruiterId = "rec-b",
                CategoryId = 1,
                Title = "Closed Job With Old Score",
                Description = "Desc",
                Address = "HN",
                Salary = 42000m,
                Urgent = false,
                Status = JobStatus.Closed,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Approved,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                FeaturedScore = 99.5d,
                CreatedAtUtc = nowUtc.AddDays(-3)
            });

        seedDb.JobTimeSlots.AddRange(
            new JobTimeSlot { Id = 101, JobId = 1, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 3 },
            new JobTimeSlot { Id = 102, JobId = 2, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 },
            new JobTimeSlot { Id = 103, JobId = 3, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 },
            new JobTimeSlot { Id = 104, JobId = 4, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 });

        await seedDb.SaveChangesAsync();

        var scoringOptions = new FeaturedJobScoringOptions { Enabled = true, IntervalMinutes = 10, BatchSize = 100 };
        var services = new ServiceCollection();
        services.AddScoped<CampusJobDbContext>(_ => new TestDbContext(dbOptions));
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddSingleton(scoringOptions);
        services.AddScoped<RecalculateFeaturedScoresHandler>();
        await using var provider = services.BuildServiceProvider();

        using var worker = new FeaturedJobScoringWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<FeaturedJobScoringWorker>.Instance,
            Options.Create(scoringOptions));

        await worker.RunOnceAsync();

        await using var verifyDb = new TestDbContext(dbOptions);
        var repo = new JobRepository(verifyDb);

        await repo.IncrementViewCountAsync(1);
        var job1 = await verifyDb.Jobs.AsNoTracking().SingleAsync(j => j.Id == 1);
        var job5 = await verifyDb.Jobs.AsNoTracking().SingleAsync(j => j.Id == 5);

        Assert.Equal(11, job1.ViewCount);
        Assert.True(job1.FeaturedScore > 0);
        Assert.NotNull(job1.FeaturedScoreUpdatedAtUtc);
        Assert.Equal(0d, job5.FeaturedScore);

        var featured = await repo.GetFeaturedJobsAsync(limit: 6, maxJobsPerRecruiter: 2);
        Assert.Equal(3, featured.Count);
        Assert.Equal(2, featured.Count(j => j.RecruiterId == "rec-a"));
        Assert.Equal(1, featured.Count(j => j.RecruiterId == "rec-b"));
        Assert.Equal(1, featured[0].Id);
    }
}
