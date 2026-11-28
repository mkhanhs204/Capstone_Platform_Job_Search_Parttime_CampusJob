using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class ProjectOfferDeadlineEditTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Key = "ProjectDeadline_Http_Test_Key_Not_An_Actual_Secret_1234567890";
    private readonly MutableClock _clock = new();

    [ApplicationMySqlTheory]
    [InlineData(false, 4023)]
    [InlineData(true, 4023)]
    public async Task HttpEditRejectsInvalidatingDeadlineAndRollsBackOtherChanges(bool delivery, int code)
    {
        var data = await SeedAsync(ApplicationStatus.Offered, allowAppliedJobEdit: true);
        var original = await CommandAsync(data.Scenario.JobId);
        var command = original with { Salary = original.Salary + 1000,
            ExpiredAtUtc = _clock.UtcNow.AddHours(3), Deadline = delivery ? _clock.UtcNow.AddHours(4) : original.Deadline };
        await using var host = await HostAsync();
        using var client = new HttpClient { BaseAddress = new(host.Urls.Single()) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/jobs/{original.JobId}", command)).StatusCode);
        Authorize(client, data.Scenario.Owner, "JOBSEEKER");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/jobs/{original.JobId}", command)).StatusCode);
        Authorize(client, "another-recruiter", "RECRUITER");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/jobs/{original.JobId}", command)).StatusCode);
        Authorize(client, data.Recruiter, "RECRUITER");
        var response = await client.PutAsJsonAsync($"/api/jobs/{original.JobId}", command);
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, json);
        Assert.Equal(code, JsonDocument.Parse(json).RootElement.GetProperty("Code").GetInt32());
        await using var check = database.Context();
        var job = (await check.Jobs.FindAsync(original.JobId))!;
        Assert.Equal(original.Salary, job.Salary);
        Assert.Equal(original.ExpiredAtUtc, job.ExpiredAtUtc);
        Assert.Equal(original.Deadline, job.Deadline);
        Assert.Equal(data.Expires, (await check.Applications.FindAsync(data.ApplicationId))!.OfferExpiresAtUtc);
        Assert.Empty(await check.NotificationOutboxes.Where(o => o.ApplicationId == data.ApplicationId).ToArrayAsync());
    }

    [ApplicationMySqlTheory]
    [InlineData(8)] // BR-43 blocks deadline change on applied job, while allowed text-only edit preserves sent offer
    [InlineData(30)]
    public async Task HttpEditAtOrAfterStoredExpiryLeavesOfferUnchanged(int hours)
    {
        var data = await SeedAsync(ApplicationStatus.Offered, allowAppliedJobEdit: true);
        var baseCmd = await CommandAsync(data.Scenario.JobId);
        await using var host = await HostAsync();
        using var client = new HttpClient { BaseAddress = new(host.Urls.Single()) };
        Authorize(client, data.Recruiter, "RECRUITER");

        // Changing core deadline terms on an applied job is blocked by BR-43 (HTTP 409, Code 4023).
        var coreEdit = baseCmd with { ExpiredAtUtc = _clock.UtcNow.AddHours(hours), Deadline = _clock.UtcNow.AddHours(hours + 1) };
        var blocked = await client.PutAsJsonAsync($"/api/jobs/{baseCmd.JobId}", coreEdit);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        // Allowed text-only edit under ChangesRequested succeeds and never alters the sent offer deadline.
        var textEdit = baseCmd with { Title = $"Updated title ({hours}h)" };
        var response = await client.PutAsJsonAsync($"/api/jobs/{baseCmd.JobId}", textEdit);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await using var check = database.Context();
        var offer = await check.Applications.Include(a => a.Job).SingleAsync(a => a.Id == data.ApplicationId);
        Assert.Equal(data.Expires, offer.OfferExpiresAtUtc);
        Assert.Equal(data.Expires, CampusJob.Application.Features.Offers.OfferDeadlinePolicy.Evaluate(offer, _clock.UtcNow).EffectiveDeadlineUtc);
    }

    [ApplicationMySqlFact]
    public async Task EditWaitsForConcurrentSendThenReadsItsFreshReservation()
    {
        var data = await SeedAsync(ApplicationStatus.Pending);
        await using var sending = database.Context();
        await using var editing = database.Context();
        var repository = new JobRepository(editing, _clock);
        var stale = (await repository.GetWithDetailsByIdAsync(data.Scenario.JobId))!;
        stale.ExpiredAtUtc = _clock.UtcNow.AddHours(3);
        var gate = new CommitGate(new EfUnitOfWork(sending));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var send = Send(sending, data, gate).HandleAsync(new(data.Scenario.JobId, data.ApplicationId), timeout.Token);
        await gate.Flushed.Task.WaitAsync(timeout.Token);
        var editUnit = new EfUnitOfWork(editing);
        await editUnit.BeginReadCommittedTransactionAsync(timeout.Token);
        var validation = repository.ValidateShiftChangesForUpdateAsync(stale, _clock.UtcNow, timeout.Token);
        try { await database.WaitForRowLockAsync(editing, timeout.Token, "jobs"); }
        finally { gate.Release.TrySetResult(); }
        Assert.True((await send).IsSuccess);
        var error = await Assert.ThrowsAsync<AppException>(() => validation);
        Assert.Same(ErrorCode.ProjectRecruitmentDeadlineConflictsWithOffer, error.ErrorCode);
        await editUnit.RollbackTransactionAsync(timeout.Token);
    }

    [ApplicationMySqlFact]
    public async Task SendWaitingBehindEditUsesTheCommittedRecruitmentDeadline()
    {
        var data = await SeedAsync(ApplicationStatus.Pending);
        await using var editing = database.Context();
        var repository = new JobRepository(editing, _clock);
        var job = (await repository.GetWithDetailsByIdAsync(data.Scenario.JobId))!;
        job.ExpiredAtUtc = _clock.UtcNow.AddHours(3);
        var unit = new EfUnitOfWork(editing);
        await unit.BeginReadCommittedTransactionAsync();
        await repository.ValidateShiftChangesForUpdateAsync(job, _clock.UtcNow);
        await unit.SaveChangesAsync();
        await using var sending = database.Context();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var send = Send(sending, data).HandleAsync(new(data.Scenario.JobId, data.ApplicationId), timeout.Token);
        try { await database.WaitForRowLockAsync(sending, timeout.Token, "jobs"); }
        finally { await unit.CommitTransactionAsync(timeout.Token); }
        Assert.True((await send).IsSuccess);
        await using var check = database.Context();
        Assert.Equal(job.ExpiredAtUtc, (await check.Applications.FindAsync(data.ApplicationId))!.OfferExpiresAtUtc);
        Assert.Single(await check.NotificationOutboxes.Where(o => o.ApplicationId == data.ApplicationId).ToArrayAsync());
    }

    [ApplicationMySqlTheory]
    [InlineData(0, false)] // recruitment deadline equals the new time
    [InlineData(-2, true)] // both deadlines elapsed while waiting
    public async Task HttpEditRejectsDeadlinesThatElapsedWhileWaitingForTheJobLock(int recruitmentOffset, bool deliveryElapsed)
    {
        var data = await SeedAsync(ApplicationStatus.Offered, allowAppliedJobEdit: true);
        var original = await CommandAsync(data.Scenario.JobId);
        var afterWait = data.Expires.AddSeconds(1);
        var command = original with
        {
            Salary = original.Salary + 1000,
            ExpiredAtUtc = afterWait.AddSeconds(recruitmentOffset),
            Deadline = deliveryElapsed ? afterWait.AddSeconds(-1) : original.Deadline
        };
        await using var host = await HostAsync();
        using var client = new HttpClient { BaseAddress = new(host.Urls.Single()) };
        Authorize(client, data.Recruiter, "RECRUITER");
        _clock.Now = afterWait;
        using var response = await client.PutAsJsonAsync($"/api/jobs/{command.JobId}", command);
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, json);
        Assert.Equal(4023, JsonDocument.Parse(json).RootElement.GetProperty("Code").GetInt32());

        await using (var read = database.Context())
        {
            var job = (await read.Jobs.FindAsync(original.JobId))!;
            Assert.Equal(original.ExpiredAtUtc, job.ExpiredAtUtc);
            Assert.Equal(original.Deadline, job.Deadline);
            Assert.Equal(original.Salary, job.Salary);
            var offer = (await read.Applications.FindAsync(data.ApplicationId))!;
            Assert.Equal(ApplicationStatus.Offered, offer.Status);
            Assert.Equal(data.Expires, offer.OfferExpiresAtUtc);
        }

        foreach (var expected in new[] { true, false })
        {
            await using var expiration = database.Context();
            var result = await new ExpireJobOfferHandler(new ApplicationRepository(expiration), new EfUnitOfWork(expiration),
                _clock, NullLogger<ExpireJobOfferHandler>.Instance).HandleAsync(new(data.ApplicationId, data.Scenario.Owner));
            Assert.Equal(expected, result.Value);
        }
        await using var check = database.Context();
        var expired = (await check.Applications.FindAsync(data.ApplicationId))!;
        Assert.Equal(ApplicationStatus.OfferExpired, expired.Status);
        Assert.Equal(data.Expires, expired.OfferExpiresAtUtc);
        Assert.Equal("OFFER_EXPIRED", (await check.ApplicationStatusHistories.SingleAsync(h => h.ApplicationId == data.ApplicationId)).NewStatus);
        Assert.Equal(2, await check.NotificationOutboxes.CountAsync(o => o.ApplicationId == data.ApplicationId));
    }

    [ApplicationMySqlFact]
    public async Task HttpEditCanSaveFutureDeadlinesAfterOfferExpiresWhileWaiting()
    {
        var data = await SeedAsync(ApplicationStatus.Offered, allowAppliedJobEdit: true);
        var afterWait = data.Expires.AddSeconds(1);
        var command = (await CommandAsync(data.Scenario.JobId)) with { Title = "Edited after offer expiry" };
        using var response = await EditAfterWaitingAsync(data, command, afterWait);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await using var check = database.Context();
        Assert.Equal(command.Title, (await check.Jobs.FindAsync(command.JobId))!.Title);
        Assert.Equal(data.Expires, (await check.Applications.FindAsync(data.ApplicationId))!.OfferExpiresAtUtc);
    }

    private async Task<HttpResponseMessage> EditAfterWaitingAsync(ProjectScenario data, UpdateJobPostingCommand command, DateTime afterWait)
    {
        var requestContext = new TaskCompletionSource<CampusJobDbContext>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await HostAsync(db => requestContext.TrySetResult(db));
        using var client = new HttpClient { BaseAddress = new(host.Urls.Single()) };
        Authorize(client, data.Recruiter, "RECRUITER");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var holder = database.Context();
        await using var transaction = await holder.Database.BeginTransactionAsync();
        await holder.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {command.JobId} FOR UPDATE")
            .AsNoTracking().ToListAsync(timeout.Token);
        var response = client.PutAsJsonAsync($"/api/jobs/{command.JobId}", command, timeout.Token);
        try
        {
            var editing = await requestContext.Task.WaitAsync(timeout.Token);
            await database.WaitForRowLockAsync(editing, timeout.Token, "jobs");
            _clock.Now = afterWait;
        }
        finally { await transaction.RollbackAsync(CancellationToken.None); }
        return await response;
    }

    [ApplicationMySqlFact]
    public async Task MalformedTermsAreNotRepairedAndConfirmedDoesNotAcquireANewDeadlineRule()
    {
        var data = await SeedAsync(ApplicationStatus.Offered);
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(data.Scenario.JobId))!;
            job.ExpiredAtUtc = _clock.UtcNow.AddHours(2); // simulate a pre-existing invalidating edit
            await seed.SaveChangesAsync();
        }
        await using (var editing = database.Context())
        {
            var repo = new JobRepository(editing, _clock);
            var job = (await repo.GetWithDetailsByIdAsync(data.Scenario.JobId))!;
            job.ExpiredAtUtc = _clock.UtcNow.AddHours(10);
            var unit = new EfUnitOfWork(editing); await unit.BeginReadCommittedTransactionAsync();
            var error = await Assert.ThrowsAsync<AppException>(() => repo.ValidateShiftChangesForUpdateAsync(job, _clock.UtcNow));
            Assert.Same(ErrorCode.OfferTermsInvalid, error.ErrorCode);
            await unit.RollbackTransactionAsync();
        }
        await using (var seed = database.Context())
        {
            var application = (await seed.Applications.FindAsync(data.ApplicationId))!;
            application.MoveToTestStatus(ApplicationStatus.Confirmed);
            await seed.SaveChangesAsync();
        }
        await using (var editing = database.Context())
        {
            var repo = new JobRepository(editing, _clock);
            var job = (await repo.GetWithDetailsByIdAsync(data.Scenario.JobId))!;
            job.ExpiredAtUtc = _clock.UtcNow.AddHours(1); job.Deadline = _clock.UtcNow.AddHours(2);
            var unit = new EfUnitOfWork(editing); await unit.BeginReadCommittedTransactionAsync();
            await repo.ValidateShiftChangesForUpdateAsync(job, _clock.UtcNow);
            await unit.CommitTransactionAsync();
        }
        await using var check = database.Context();
        Assert.Equal(data.Expires, (await check.Applications.FindAsync(data.ApplicationId))!.OfferExpiresAtUtc);
    }

    [ApplicationMySqlTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditWaitsForConfirmOrExpiryAndPreservesItsCommittedOutcome(bool confirm)
    {
        var data = await SeedAsync(ApplicationStatus.Offered);
        await using var mutating = database.Context();
        await using var editing = database.Context();
        var repository = new JobRepository(editing, _clock);
        var edited = (await repository.GetWithDetailsByIdAsync(data.Scenario.JobId))!;
        var gate = new CommitGate(new EfUnitOfWork(mutating));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        Task mutation;
        if (confirm)
        {
            var selected = (await new ApplicationRepository(mutating).GetMyApplicationDetailAsync(
                data.ApplicationId, data.Scenario.Owner, timeout.Token))!;
            var version = OfferImpactCalculator.Calculate(selected, [selected], _clock.UtcNow).ImpactVersion;
            mutation = new RespondToJobOfferHandler(new ApplicationRepository(mutating), new Actor(data.Scenario.Owner),
                new UserRepository(mutating), gate, _clock, NullLogger<RespondToJobOfferHandler>.Instance)
                .ConfirmAsync(data.ApplicationId, version, timeout.Token);
        }
        else
        {
            _clock.Now = data.Expires;
            mutation = new ExpireJobOfferHandler(new ApplicationRepository(mutating), gate, _clock,
                NullLogger<ExpireJobOfferHandler>.Instance)
                .HandleAsync(new(data.ApplicationId, data.Scenario.Owner), timeout.Token);
        }
        await gate.Flushed.Task.WaitAsync(timeout.Token);
        edited.ExpiredAtUtc = _clock.UtcNow.AddHours(3);
        edited.Deadline = _clock.UtcNow.AddHours(4);
        var unit = new EfUnitOfWork(editing);
        await unit.BeginReadCommittedTransactionAsync(timeout.Token);
        var validation = repository.ValidateShiftChangesForUpdateAsync(edited, _clock.UtcNow, timeout.Token);
        try { await database.WaitForRowLockAsync(editing, timeout.Token, "jobs"); }
        finally { gate.Release.TrySetResult(); }
        await mutation;
        await validation;
        await unit.CommitTransactionAsync(timeout.Token);
        await using var check = database.Context();
        var result = (await check.Applications.FindAsync(data.ApplicationId))!;
        Assert.Equal(confirm ? ApplicationStatus.Confirmed : ApplicationStatus.OfferExpired, result.Status);
        Assert.Equal(data.Expires, result.OfferExpiresAtUtc);
        Assert.Single(await check.ApplicationStatusHistories.Where(h => h.ApplicationId == data.ApplicationId).ToArrayAsync());
        Assert.Equal(confirm ? 1 : 2, await check.NotificationOutboxes.CountAsync(o => o.ApplicationId == data.ApplicationId));
    }

    private async Task<ProjectScenario> SeedAsync(ApplicationStatus status, bool allowAppliedJobEdit = false)
    {
        var scenario = await database.SeedAsync();
        await using var db = database.Context();
        var job = (await db.Jobs.Include(j => j.JobTimeSlots).Include(j => j.JobCandidateCriteria).SingleAsync(j => j.Id == scenario.JobId));
        db.JobTimeSlots.RemoveRange(job.JobTimeSlots); db.JobCandidateCriteria.RemoveRange(job.JobCandidateCriteria);
        job.JobType = JobType.ProjectDeadline; job.IsRemote = true; job.SalaryType = SalaryType.Project; job.Salary = 1_000_000;
        job.Title = "Project deadline guard test"; job.Description = "Project description for deadline tests."; job.Address = "Online work";
        job.Vacancies = 3; job.ExpiredAtUtc = _clock.UtcNow.AddHours(10); job.Deadline = _clock.UtcNow.AddDays(2);
        job.CreatedAtUtc = _clock.UtcNow.AddDays(-1);
        if (allowAppliedJobEdit)
            job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        var expires = _clock.UtcNow.AddHours(8);
        var application = new JobApplication { JobId = job.Id, JobSeekerId = scenario.Owner };
        application.MoveToTestStatus(status);
        if (status == ApplicationStatus.Offered) { application.OfferedAtUtc = _clock.UtcNow; application.OfferExpiresAtUtc = expires; }
        db.Applications.Add(application); await db.SaveChangesAsync();
        return new(scenario, job.RecruiterId, application.Id, expires);
    }

    private async Task<UpdateJobPostingCommand> CommandAsync(long id)
    {
        await using var db = database.Context(); var job = (await db.Jobs.FindAsync(id))!;
        return new() { JobId = id, CategoryId = job.CategoryId, Title = job.Title, Description = job.Description,
            Address = job.Address, Salary = job.Salary, SalaryType = job.SalaryType, JobType = job.JobType,
            IsRemote = true, Vacancies = job.Vacancies, ExpiredAtUtc = job.ExpiredAtUtc, Deadline = job.Deadline };
    }

    private SendJobOfferHandler Send(CampusJobDbContext db, ProjectScenario data, IUnitOfWork? unit = null)
        => new(new Actor(data.Recruiter), new JobRepository(db, _clock), new ApplicationRepository(db), unit ?? new EfUnitOfWork(db), _clock);

    private async Task<WebApplication> HostAsync(Action<CampusJobDbContext>? onContextCreated = null)
    {
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Host.UseDefaultServiceProvider(o => o.ValidateOnBuild = false);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SecretKey"] = Key,
            ["Jwt:Issuer"] = "project-deadline-tests", ["Jwt:Audience"] = "project-deadline-tests" });
        builder.Services.AddControllers().AddApplicationPart(typeof(JobsController).Assembly).AddControllersAsServices();
        builder.Services.AddJwtAuthentication(builder.Configuration); builder.Services.AddTestJwtSession(); builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor(); builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddScoped(_ =>
        {
            var context = database.Context();
            onContextCreated?.Invoke(context);
            return context;
        });
        builder.Services.AddScoped<IJobRepository, JobRepository>();
        builder.Services.AddScoped<IRecruiterRepository, RecruiterRepository>(); builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton<IClock>(_clock); builder.Services.AddSingleton<ILocationService, Location>();
        builder.Services.AddSingleton(new AnalyzeJobHandler(new Ai(), new())); builder.Services.AddSingleton<UpdateJobPostingValidator>();
        builder.Services.AddScoped<UpdateJobPostingHandler>();
        builder.Services.AddTransient(sp => new JobsController(null!, null!, null!, sp.GetRequiredService<UpdateJobPostingHandler>(),
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!));
        var app = builder.Build(); app.UseMiddleware<ExceptionHandlingMiddleware>(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync(); return app;
    }

    private static void Authorize(HttpClient client, string id, string role)
    {
        var token = new JwtSecurityToken("project-deadline-tests", "project-deadline-tests", TestJwtSessionHelper.CreateClaims(id, role),
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10), new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }

    private sealed record ProjectScenario(ApplicationScenario Scenario, string Recruiter, long ApplicationId, DateTime Expires);
    private sealed class MutableClock : IClock
    {
        public DateTime Now { get; set; } = AtWholeSecond();
        public DateTime UtcNow => Now;
        private static DateTime AtWholeSecond()
        { var now = DateTime.UtcNow; return new(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc); }
    }
    private sealed class Actor(string id) : ICurrentUser
    { public string? UserId => id; public string? Email => null; public string? Role => "RECRUITER"; public bool IsAuthenticated => true; }
    private sealed class Location : ILocationService
    {
        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default) => Task.FromResult<(double, double)?>(null);
        public Task<double> CalculateDistanceKmAsync(double a, double b, double c, double d, CancellationToken cancellationToken = default) => Task.FromResult(0d);
    }
    private sealed class Ai : IAIClient
    {
        public Task<AiScreeningResult> ScreenApplicationAsync(string a, string b, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<AiModerationResult> ModerateContentAsync(string type, string text, CancellationToken cancellationToken = default) => Task.FromResult(new AiModerationResult(AiAnalysisStatus.Success, [], "Approved"));
    }
    private sealed class CommitGate(IUnitOfWork inner) : IUnitOfWork
    {
        public TaskCompletionSource Flushed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task BeginTransactionAsync(CancellationToken token = default) => inner.BeginTransactionAsync(token);
        public Task BeginReadCommittedTransactionAsync(CancellationToken token = default) => inner.BeginReadCommittedTransactionAsync(token);
        public Task<int> SaveChangesAsync(CancellationToken token = default) => inner.SaveChangesAsync(token);
        public Task RollbackTransactionAsync(CancellationToken token = default) => inner.RollbackTransactionAsync(token);
        public async Task CommitTransactionAsync(CancellationToken token = default)
        { await inner.SaveChangesAsync(token); Flushed.TrySetResult(); await Release.Task.WaitAsync(token); await inner.CommitTransactionAsync(token); }
    }
}
