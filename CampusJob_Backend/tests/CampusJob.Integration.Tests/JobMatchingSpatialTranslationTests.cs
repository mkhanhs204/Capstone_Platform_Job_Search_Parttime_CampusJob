using System.Data;
using System.Data.Common;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

public sealed class JobMatchingSpatialTranslationTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    [Fact]
    public async Task GetCandidateJobsForMatchingAsync_TranslatesSpatialBoundingBoxDistanceAndLimitsWithoutLoadingGraph()
    {
        var capture = new CaptureCommands();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnection(), capture)
            .Options);

        var repository = new JobRepository(context);
        var jobs = await repository.GetCandidateJobsForMatchingAsync(
            seekerLatitude: 21.0285,
            seekerLongitude: 105.8542,
            maxDistanceKm: 10.0,
            candidateLimit: 150);

        Assert.Empty(jobs);
        Assert.Equal(2, capture.Commands.Count);

        var onsiteSql = capture.Commands[0];
        Assert.Contains("ST_Contains", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ST_Distance", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LIMIT", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("EXISTS", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("JOIN `job_time_slots`", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("JOIN `job_recurring_shifts`", onsiteSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("JOIN `applications`", onsiteSql, StringComparison.OrdinalIgnoreCase);

        var remoteSql = capture.Commands[1];
        Assert.Contains("`is_remote`", remoteSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LIMIT", remoteSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("EXISTS", remoteSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("JOIN `job_time_slots`", remoteSql, StringComparison.OrdinalIgnoreCase);
    }

    [ApplicationMySqlFact]
    public async Task GetCandidateJobsForMatchingAsync_ExecutesOnRealMySqlAndFiltersBySpatialRadiusAndRemote()
    {
        await using var context = database.Context();
        var suffix = Guid.NewGuid().ToString("N");
        var recruiterRole = await context.Roles.SingleAsync(r => r.Name == "RECRUITER");
        var factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var recruiterId = "rec_spatial_" + suffix;

        var category = new Category { Name = "spatial-cat-" + suffix };
        var recruiter = new Recruiter
        {
            Id = recruiterId,
            CompanyName = "Spatial Test Co",
            Location = factory.CreatePoint(new Coordinate(105.8542, 21.0285)),
            User = new User
            {
                Id = recruiterId,
                Username = recruiterId,
                Email = recruiterId + "@example.test",
                Role = recruiterRole,
                AccountStatus = AccountStatus.Active
            }
        };
        context.Categories.Add(category);
        context.Recruiters.Add(recruiter);
        await context.SaveChangesAsync();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

        // 1. Onsite job ~1.1 km away from Hanoi center (21.0285, 105.8542) -> should MATCH within 10km
        var nearbyOnsite = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Nearby Onsite Job",
            Description = "Close to seeker",
            Address = "Hoan Kiem, Ha Noi",
            Location = factory.CreatePoint(new Coordinate(105.8542, 21.0385)),
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(9),
                    EndTime = TimeSpan.FromHours(13),
                    Vacancies = 2
                }
            }
        };

        // 2. Onsite job ~15 km away -> should be EXCLUDED by 10km spatial filter in SQL
        var farOnsite = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Far Onsite Job",
            Description = "Too far from seeker",
            Address = "Dong Anh, Ha Noi",
            Location = factory.CreatePoint(new Coordinate(105.8542, 21.1650)),
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(9),
                    EndTime = TimeSpan.FromHours(13),
                    Vacancies = 2
                }
            }
        };

        // 3. Remote job in HCMC (>1000km away) -> should MATCH because IsRemote = true
        var remoteJob = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Remote Project Job",
            Description = "Work online from anywhere",
            Address = "Remote",
            Location = factory.CreatePoint(new Coordinate(106.7009, 10.7769)),
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            Vacancies = 1,
            Deadline = DateTime.UtcNow.AddDays(7),
            Salary = 1500000m,
            SalaryType = SalaryType.Project,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved
        };

        context.Jobs.AddRange(nearbyOnsite, farOnsite, remoteJob);
        await context.SaveChangesAsync();

        var repository = new JobRepository(context);
        var candidates = await repository.GetCandidateJobsForMatchingAsync(
            seekerLatitude: 21.0285,
            seekerLongitude: 105.8542,
            maxDistanceKm: 10.0,
            candidateLimit: 50);

        Assert.Contains(candidates, j => j.Id == nearbyOnsite.Id);
        Assert.Contains(candidates, j => j.Id == remoteJob.Id);
        Assert.DoesNotContain(candidates, j => j.Id == farOnsite.Id);
    }

    private sealed class OfflineConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureCommands : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            var table = new DataTable();
            table.Columns.Add("id", typeof(long));
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
