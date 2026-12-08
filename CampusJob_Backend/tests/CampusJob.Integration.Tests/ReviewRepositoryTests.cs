using System.Data;
using System.Data.Common;
using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class ReviewRepositoryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetReviews_TranslatesToBoundedOrderedMySqlQuery(bool filtered)
    {
        var database = new OfflineDatabase();
        var capture = new CaptureCommand();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(database, capture)
            .Options;
        await using var context = new CampusJobDbContext(options);
        using var cancellation = new CancellationTokenSource();

        var rows = await new ReviewRepository(context).GetReviewsAsync(
            filtered ? 100 : null, 11, filtered ? 2 : null, filtered ? true : null,
            filtered ? "recruiter-1" : null, filtered ? "student-1" : null,
            filtered ? 42 : null, cancellation.Token);

        Assert.Empty(rows);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(1, capture.Executions);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("DESC", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.Contains("LEFT JOIN", capture.Sql);
        Assert.Contains("`applications`", capture.Sql);
        Assert.Contains("`jobs`", capture.Sql);
        Assert.Equal(cancellation.Token, capture.Token);
        Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 11));

        if (filtered)
        {
            Assert.Contains("WHERE", capture.Sql);
            Assert.Contains("<", capture.Sql);
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 100L));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 2));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, true));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, "recruiter-1"));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, "student-1"));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 42L));
        }
        else
        {
            Assert.DoesNotContain("WHERE", capture.Sql);
        }
    }

    [Fact]
    public async Task ReputationAndReviews_Apply12MonthNoShow_AllTimeCompletedAndRating_AndTemporaryDisputeHide()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase($"review-policy-test-{Guid.NewGuid():N}")
            .Options;

        await using var context = new CampusJobDbContext(options);
        var nowUtc = DateTime.UtcNow;

        var point = new NetTopologySuite.Geometries.Point(105.8, 21.0) { SRID = 4326 };
        context.Users.AddRange(
            new User { Id = "rec-1", Username = "rec1", Email = "rec1@test.com", FullName = "Recruiter One" },
            new User { Id = "seek-1", Username = "seek1", Email = "seek1@test.com", FullName = "Student One" });
        context.Recruiters.Add(new Recruiter { Id = "rec-1", CompanyName = "Campus Studio", IsVerified = true, Location = point });
        context.JobSeekers.Add(new JobSeeker { Id = "seek-1", Location = point });

        var onlineJob = new Job { Id = 10, RecruiterId = "rec-1", Title = "Thiết kế Online", JobType = JobType.ProjectDeadline, IsRemote = true, Location = point, Salary = 500000m };
        var offlineJob = new Job { Id = 11, RecruiterId = "rec-1", Title = "Phục vụ Offline", JobType = JobType.SpecificShift, IsRemote = false, Location = point, Salary = 30000m };
        context.Jobs.AddRange(onlineJob, offlineJob);

        // Old completed (>12m ago) -> STILL counted in CompletedCount (all-time)
        var oldCompleted = new ApplicationEntity { Id = 101, JobId = 10, JobSeekerId = "seek-1", CompletedAtUtc = nowUtc.AddMonths(-15), UpdatedAtUtc = nowUtc.AddMonths(-15) };
        oldCompleted.MoveToTestStatus(ApplicationStatus.Completed);
        oldCompleted.UpdatedAtUtc = nowUtc.AddMonths(-15);

        // Recent completed -> counted in CompletedCount
        var recentCompleted = new ApplicationEntity { Id = 102, JobId = 10, JobSeekerId = "seek-1", CompletedAtUtc = nowUtc.AddDays(-3), UpdatedAtUtc = nowUtc.AddDays(-3) };
        recentCompleted.MoveToTestStatus(ApplicationStatus.Completed);

        // Old NoShow (>12m ago) -> NOT counted in NoShowCount (12 months)
        var oldNoShow = new ApplicationEntity { Id = 103, JobId = 11, JobSeekerId = "seek-1" };
        oldNoShow.MoveToTestStatus(ApplicationStatus.NoShow);
        oldNoShow.UpdatedAtUtc = nowUtc.AddMonths(-14);

        // Recent NoShow (2m ago) -> COUNTED in NoShowCount (12 months)
        var recentNoShow = new ApplicationEntity { Id = 104, JobId = 11, JobSeekerId = "seek-1" };
        recentNoShow.MoveToTestStatus(ApplicationStatus.NoShow);
        recentNoShow.UpdatedAtUtc = nowUtc.AddMonths(-2);

        context.Applications.AddRange(oldCompleted, recentCompleted, oldNoShow, recentNoShow);

        // Two online reviews: one old (15m ago, 5★) and one recent (2d ago, 1★ disputed)
        context.Reviews.AddRange(
            new Review { Id = 201, ApplicationId = 101, RecruiterId = "rec-1", JobSeekerId = "seek-1", Rating = 5, Comment = "Xuất sắc", CreatedAtUtc = nowUtc.AddMonths(-15) },
            new Review { Id = 202, ApplicationId = 102, RecruiterId = "rec-1", JobSeekerId = "seek-1", Rating = 1, Comment = "Đánh giá ác ý", CreatedAtUtc = nowUtc.AddDays(-2) });

        // Seeker reports review #202 (Pending)
        var report = new Report
        {
            Id = 301,
            ReporterId = "seek-1",
            TargetType = ReportTargetType.Review,
            TargetId = "202",
            Reason = "Sai sự thật",
            Status = ReportStatus.Pending,
            CreatedAtUtc = nowUtc.AddDays(-1)
        };
        context.Reports.Add(report);
        await context.SaveChangesAsync();

        var appRepo = new ApplicationRepository(context);
        var reviewRepo = new ReviewRepository(context);

        // 1. While report is Pending: #202 is temporarily hidden from recruiter & average rating; #201 (>12m) STILL counts
        var statsWhileDisputed = await appRepo.GetCandidatesReputationStatsAsync(["seek-1"]);
        var s1 = statsWhileDisputed["seek-1"];
        Assert.Equal(2, s1.CompletedCount); // all-time
        Assert.Equal(1, s1.NoShowCount);    // last 12 months only
        Assert.Equal(5.0, s1.AverageRating);
        Assert.Equal(1, s1.TotalReviews);

        var recruiterHistoryWhileDisputed = await reviewRepo.GetCandidateHistoricalReviewsAsync("seek-1", "other-rec", 0, 20);
        Assert.Single(recruiterHistoryWhileDisputed);
        Assert.Equal(201, recruiterHistoryWhileDisputed[0].ReviewId);
        // Thông tin tin tuyển dụng nội bộ của NTD khác phải được ẩn
        Assert.False(recruiterHistoryWhileDisputed[0].IsCurrentRecruiter);
        Assert.Equal(0, recruiterHistoryWhileDisputed[0].JobId);
        Assert.Equal(string.Empty, recruiterHistoryWhileDisputed[0].JobTitle);

        // NTD sở hữu đánh giá vẫn thấy tên công việc của chính mình
        var ownHistory = await reviewRepo.GetCandidateHistoricalReviewsAsync("seek-1", "rec-1", 0, 20);
        Assert.Single(ownHistory);
        Assert.True(ownHistory[0].IsCurrentRecruiter);
        Assert.Equal(10, ownHistory[0].JobId);
        Assert.False(string.IsNullOrWhiteSpace(ownHistory[0].JobTitle));

        var myReviews = await reviewRepo.GetMyReviewsAsync("seek-1");
        Assert.Equal(2, myReviews.Count);
        var disputedItem = myReviews.Single(x => x.ReviewId == 202);
        Assert.Equal("PENDING", disputedItem.DisputeStatus);
        Assert.False(disputedItem.CanReport);
        var cleanItem = myReviews.Single(x => x.ReviewId == 201);
        Assert.Equal("NONE", cleanItem.DisputeStatus);
        Assert.True(cleanItem.CanReport);

        // 2. When manager rejects report: #202 is restored to recruiter history & average rating (5 + 1)/2 = 3.0
        report.Status = ReportStatus.Rejected;
        await context.SaveChangesAsync();

        var statsAfterReject = await appRepo.GetCandidatesReputationStatsAsync(["seek-1"]);
        var s2 = statsAfterReject["seek-1"];
        Assert.Equal(3.0, s2.AverageRating);
        Assert.Equal(2, s2.TotalReviews);

        var recruiterHistoryAfterReject = await reviewRepo.GetCandidateHistoricalReviewsAsync("seek-1", "other-rec", 0, 20);
        Assert.Equal(2, recruiterHistoryAfterReject.Count);
    }

    [Fact]
    public async Task GetJobCandidatesPaged_SortByRating_ExcludesDisputedAndOfflineReviews()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase($"sort_rating_{Guid.NewGuid():N}")
            .Options;

        await using var context = new CampusJobDbContext(options);
        var nowUtc = DateTime.UtcNow;

        var point = new NetTopologySuite.Geometries.Point(105.8, 21.0) { SRID = 4326 };
        context.Users.AddRange(
            new User { Id = "rec-sort", Username = "recsort", Email = "recsort@test.vn", FullName = "Recruiter Sort" },
            new User { Id = "seek-a", Username = "seeka", Email = "a@test.vn", FullName = "Seeker A" },
            new User { Id = "seek-b", Username = "seekb", Email = "b@test.vn", FullName = "Seeker B" }
        );
        context.JobSeekers.AddRange(
            new JobSeeker { Id = "seek-a", Location = point },
            new JobSeeker { Id = "seek-b", Location = point }
        );
        context.Jobs.AddRange(
            new Job
            {
                Id = 301,
                RecruiterId = "rec-sort",
                Title = "Dự án Online",
                JobType = JobType.ProjectDeadline,
                IsRemote = true,
                Salary = 100000m,
                Location = point,
                CreatedAtUtc = nowUtc
            },
            new Job
            {
                Id = 302,
                RecruiterId = "rec-sort",
                Title = "Ca Offline",
                JobType = JobType.SpecificShift,
                IsRemote = false,
                Salary = 50000m,
                Location = point,
                CreatedAtUtc = nowUtc
            }
        );

        // Current job #301 applicants: seek-a applied earlier, seek-b applied later (so tie-breaker favors seek-b if ratings were equal)
        var pendingA = new ApplicationEntity { Id = 401, JobId = 301, JobSeekerId = "seek-a", AppliedAtUtc = nowUtc.AddHours(-2), UpdatedAtUtc = nowUtc };
        var pendingB = new ApplicationEntity { Id = 402, JobId = 301, JobSeekerId = "seek-b", AppliedAtUtc = nowUtc.AddHours(-1), UpdatedAtUtc = nowUtc };
        var completedA = new ApplicationEntity { Id = 403, JobId = 301, JobSeekerId = "seek-a", CompletedAtUtc = nowUtc.AddDays(-5), AppliedAtUtc = nowUtc.AddDays(-6), UpdatedAtUtc = nowUtc };
        completedA.MoveToTestStatus(ApplicationStatus.Completed);
        var completedBOffline = new ApplicationEntity { Id = 404, JobId = 302, JobSeekerId = "seek-b", CompletedAtUtc = nowUtc.AddDays(-5), AppliedAtUtc = nowUtc.AddDays(-6), UpdatedAtUtc = nowUtc };
        completedBOffline.MoveToTestStatus(ApplicationStatus.Completed);
        var completedBDisputed = new ApplicationEntity { Id = 405, JobId = 301, JobSeekerId = "seek-b", CompletedAtUtc = nowUtc.AddDays(-3), AppliedAtUtc = nowUtc.AddDays(-4), UpdatedAtUtc = nowUtc };
        completedBDisputed.MoveToTestStatus(ApplicationStatus.Completed);

        context.Applications.AddRange(pendingA, pendingB, completedA, completedBOffline, completedBDisputed);

        // seek-a has a clean 4★ Online review; seek-b has a 5★ Offline review + a 5★ Online review under Pending dispute
        context.Reviews.AddRange(
            new Review { Id = 501, ApplicationId = 403, RecruiterId = "rec-sort", JobSeekerId = "seek-a", Rating = 4, Comment = "Tốt", IsHidden = false, CreatedAtUtc = nowUtc.AddDays(-4) },
            new Review { Id = 502, ApplicationId = 404, RecruiterId = "rec-sort", JobSeekerId = "seek-b", Rating = 5, Comment = "Offline cũ", IsHidden = false, CreatedAtUtc = nowUtc.AddDays(-4) },
            new Review { Id = 503, ApplicationId = 405, RecruiterId = "rec-sort", JobSeekerId = "seek-b", Rating = 5, Comment = "Đang khiếu nại", IsHidden = false, CreatedAtUtc = nowUtc.AddDays(-2) }
        );
        context.Reports.Add(new Report
        {
            Id = 601,
            ReporterId = "seek-b",
            TargetType = ReportTargetType.Review,
            TargetId = "503",
            Reason = "Khiếu nại",
            Status = ReportStatus.Pending,
            CreatedAtUtc = nowUtc.AddDays(-1)
        });
        await context.SaveChangesAsync();

        var appRepo = new ApplicationRepository(context);
        var (items, totalCount) = await appRepo.GetJobCandidatesPagedAsync(
            jobId: 301,
            jobTimeSlotId: null,
            status: ApplicationStatus.Pending,
            keyword: null,
            matchedCriterionIds: null,
            matchAllCriteria: false,
            aiScreeningStatus: null,
            pageNumber: 1,
            pageSize: 10,
            cancellationToken: CancellationToken.None,
            jobRecurringShiftId: null,
            requiredCriterionIds: null,
            sort: RecruiterCandidateSort.Rating,
            scoringSettings: null,
            generalCriterionIds: []);

        Assert.Equal(2, totalCount);
        // seek-a (clean 4★ Online) MUST rank ahead of seek-b (whose 5★ reviews are Offline or Pending dispute)
        Assert.Equal("seek-a", items[0].JobSeekerId);
        Assert.Equal("seek-b", items[1].JobSeekerId);
    }

    [Fact]
    public void JobSeekersController_GetMyReviews_RequiresJobSeekerOnlyPolicy()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.GetMyReviews));
        Assert.NotNull(method);
        var authAttr = method!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .OfType<AuthorizeAttribute>()
            .FirstOrDefault();
        Assert.NotNull(authAttr);
        Assert.Equal("JobSeekerOnly", authAttr!.Policy);
    }

    // Exercise the real MySQL query translator without opening a database connection.
    private sealed class OfflineDatabase : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureCommand : DbCommandInterceptor
    {
        public int Executions { get; private set; }
        public string Sql { get; private set; } = string.Empty;
        public List<(string Name, object? Value)> Parameters { get; private set; } = [];
        public CancellationToken Token { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Executions++;
            Sql = command.CommandText;
            Parameters = command.Parameters.Cast<DbParameter>()
                .Select(parameter => (parameter.ParameterName, parameter.Value)).ToList();
            Token = cancellationToken;
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(
                new DataTable().CreateDataReader()));
        }
    }
}
