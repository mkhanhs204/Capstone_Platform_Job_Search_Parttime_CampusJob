using CampusJob.Domain.Entities;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplyForShiftEndpointTests
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("MANAGER", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", HttpStatusCode.Forbidden)]
    public async Task Withdraw_RequiresJobSeekerJwt(string? role, HttpStatusCode expected)
    {
        if (role is not null) Authenticate(role);
        using var response = await _client.PostAsync("/api/applications/1/withdraw", null);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Withdraw_CommitsHistoryAndNotificationAndRetainsReadableSnapshot()
    {
        Authenticate();
        var id = await CreatePendingAsync();
        using var response = await _client.PostAsync($"/api/applications/{id}/withdraw?jobSeekerId=someone-else", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var detailResponse = await _client.GetAsync($"/api/applications/{id}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.Equal((int)ApplicationStatus.Withdrawn, detail.RootElement.GetProperty("status").GetInt32());
        Assert.True(detail.RootElement.GetProperty("hasCvSnapshot").GetBoolean());
        using var access = await _client.GetAsync($"/api/applications/{id}/cv/access");
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);

        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var application = await context.Applications.SingleAsync();
        Assert.Equal("MANUAL_WITHDRAWAL", application.StatusReason);
        Assert.Equal(CvReference(), application.CvSnapshotUrl);
        Assert.Equal(2, await context.ApplicationStatusHistories.CountAsync());
        Assert.Equal("recruiter", (await context.Notifications.SingleAsync()).UserId);
        var outbox = await context.NotificationOutboxes.SingleAsync();
        Assert.Equal("APPLICATION_WITHDRAWN", outbox.EventType);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal("recruiter", outbox.RecipientUserId);
        Assert.All(await context.JobTimeSlots.ToArrayAsync(), shift => Assert.Equal(1, shift.Vacancies));
    }

    [Fact]
    public async Task Withdraw_RepeatedCallReturns409WithoutDuplicatingSideEffects()
    {
        Authenticate();
        var id = await CreatePendingAsync();
        using var first = await _client.PostAsync($"/api/applications/{id}/withdraw", null);
        using var repeated = await _client.PostAsync($"/api/applications/{id}/withdraw", null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(2, await context.ApplicationStatusHistories.CountAsync());
        Assert.Equal(1, await context.Notifications.CountAsync());
        Assert.Equal(1, await context.NotificationOutboxes.CountAsync());
    }

    [Theory]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.Rejected)]
    public async Task Withdraw_RejectsOtherStatesWithoutExtraHistory(ApplicationStatus status)
    {
        Authenticate();
        var id = await CreatePendingAsync();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Applications.FindAsync(id))!.MoveToTestStatus(status);
            await context.SaveChangesAsync();
        }
        using var response = await _client.PostAsync($"/api/applications/{id}/withdraw", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var check = _app.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.Equal(1, await db.ApplicationStatusHistories.CountAsync());
        Assert.Empty(await db.NotificationOutboxes.ToArrayAsync());
    }

    [Fact]
    public async Task Withdraw_HidesForeignApplicationLikeMissingOne()
    {
        Authenticate();
        var id = await CreatePendingAsync();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await context.Applications.FindAsync(id))!.JobSeekerId = "another-seeker";
            await context.SaveChangesAsync();
        }
        using var foreign = await _client.PostAsync($"/api/applications/{id}/withdraw?jobSeekerId=another-seeker", null);
        using var missing = await _client.PostAsync("/api/applications/999/withdraw", null);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(await foreign.Content.ReadAsStringAsync(), await missing.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Withdraw_StillAllowsPendingWhenJobIsHiddenOrClosed()
    {
        Authenticate();
        var id = await CreatePendingAsync();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var job = await context.Jobs.SingleAsync();
            job.IsHidden = true;
            job.Status = JobStatus.Closed;
            await context.SaveChangesAsync();
        }
        using var response = await _client.PostAsync($"/api/applications/{id}/withdraw", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<long> CreatePendingAsync()
    {
        using var response = await _client.PostAsJsonAsync("/api/applications", new { jobTimeSlotId = 1, attachCurrentCv = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<long>();
    }

    // Test-only adapter for the relational locking read. Real row locks are covered by MySQL tests.
    private sealed class TestApplicationRepository : ApplicationRepository, IApplicationRepository
    {
        private readonly CampusJobDbContext _testContext;
        private readonly TestUnitOfWork _testUnitOfWork;
        public TestApplicationRepository(CampusJobDbContext context, TestUnitOfWork unitOfWork) : base(context)
        { _testContext = context; _testUnitOfWork = unitOfWork; }

        public new Task<Job?> GetForApplicationUpdateAsync(long id, CancellationToken cancellationToken = default)
        {
            Assert.True(_testUnitOfWork.Begun);
            return _testContext.Jobs.Include(j => j.JobTimeSlots).ThenInclude(s => s.Applications)
                .Include(j => j.RecurringShifts).ThenInclude(s => s.Applications)
                .Include(j => j.Applications).Include(j => j.JobCandidateCriteria)
                .SingleOrDefaultAsync(j => j.Id == id, cancellationToken);
        }

        public new Task<JobApplication?> GetMyApplicationForUpdateAsync(long id, string owner, CancellationToken cancellationToken)
        {
            Assert.True(_testUnitOfWork.Begun);
            return _testContext.Applications.Include(item => item.Job)
                .SingleOrDefaultAsync(item => item.Id == id && item.JobSeekerId == owner, cancellationToken);
        }
    }
}
