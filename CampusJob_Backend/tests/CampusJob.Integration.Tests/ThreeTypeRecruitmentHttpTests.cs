using CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;
using System.Diagnostics;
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
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Integration.Tests;

public class ThreeTypeRecruitmentHttpTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private const string Key = "Recruitment_Http_Only_Test_Key_Not_A_Real_Secret_1234567890";

    [ApplicationMySqlTheory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task PublicApplyRecruiterOfferAndSeekerConfirmUseRealRoutesAndPreserveSnapshot(JobType type)
    {
        var data = await database.SeedAsync();
        var other = await database.SeedAsync();
        string recruiter;
        long? recurringId = null;
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(data.JobId))!;
            recruiter = job.RecruiterId; job.JobType = type; job.IsRemote = true; job.Vacancies = 1;
            job.Deadline = DateTime.UtcNow.AddDays(10); job.ExpiredAtUtc = DateTime.UtcNow.AddDays(10);
            job.AiModerationStatus = JobAiModerationStatus.Flagged; // Manager approval is a valid public override.
            job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
            var slot = (await seed.JobTimeSlots.FindAsync(data.FirstShift))!;
            seed.JobTimeSlots.RemoveRange(await seed.JobTimeSlots.Where(s => s.JobId == job.Id && s.Id != slot.Id).ToArrayAsync());
            slot.WorkDate = date; slot.StartTime = TimeSpan.FromHours(22); slot.EndTime = TimeSpan.FromHours(2);
            if (type == JobType.RecurringParttime)
            {
                var group = new JobRecurringShift { JobId=job.Id,ShiftName="HTTP overnight",DaysOfWeek="[1,2,3,4,5,6,7]",
                    StartDate=date,EndDate=date.AddDays(7),StartTime=slot.StartTime,EndTime=slot.EndTime,Vacancies=1 };
                seed.JobRecurringShifts.Add(group); await seed.SaveChangesAsync(); recurringId=group.Id;
            }
            await seed.SaveChangesAsync();
        }
        await using (var discovery = database.Context())
        {
            var repository = new JobRepository(discovery);
            Assert.Contains(await repository.GetActiveJobsAsync(), j => j.Id == data.JobId);
            Assert.True(Assert.Single(await repository.GetFeaturedScoreInputsAsync(DateTime.UtcNow, data.JobId - 1, 1)).HasAvailableShift);
        }
        await using var app = await HostAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var detail = await JsonAsync(await client.GetAsync($"/api/jobs/{data.JobId}"),HttpStatusCode.OK);
        Assert.Equal(JsonSerializer.Serialize(type),detail.GetProperty("jobType").GetRawText());
        Assert.True(detail.GetProperty("isRemote").GetBoolean());
        if(type==JobType.RecurringParttime)Assert.Single(detail.GetProperty("recurringShifts").EnumerateArray());
        var body = new {jobId=data.JobId,jobTimeSlotId=type==JobType.SpecificShift?(long?)data.FirstShift:null,jobRecurringShiftId=recurringId,coverNote="HTTP integration",attachCurrentCv=true};
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync("/api/applications",body)).StatusCode);
        Authorize(client,recruiter,"RECRUITER");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("/api/applications",body)).StatusCode);
        Authorize(client,data.Owner,"JOBSEEKER");
        var browserMode = Environment.GetEnvironmentVariable("CAMPUSJOB_THREE_TYPE_BROWSER") == "1";
        long id; var attached = true;
        if (browserMode)
        {
            var ui = await ApplyInBrowserAsync(app.Urls.Single(),client.DefaultRequestHeaders.Authorization!.Parameter!,data.Owner,data.JobId);
            id = ui.GetProperty("id").GetInt64(); attached = ui.GetProperty("attachCurrentCv").GetBoolean();
        }
        else id = (await JsonAsync(await client.PostAsJsonAsync("/api/applications",body),HttpStatusCode.Created)).GetInt64();
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync("/api/applications",body)).StatusCode);
        Authorize(client,other.Owner,"JOBSEEKER");
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync($"/api/applications/{id}")).StatusCode);
        Authorize(client,data.Owner,"JOBSEEKER");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsync($"/api/jobs/{data.JobId}/applications/{id}/offer",null)).StatusCode);
        Authorize(client,recruiter,"RECRUITER");
        await JsonAsync(await client.PostAsync($"/api/jobs/{data.JobId}/applications/{id}/offer",null),HttpStatusCode.OK);
        Authorize(client,data.Owner,"JOBSEEKER");
        var offer = await JsonAsync(await client.GetAsync($"/api/offers/{id}"),HttpStatusCode.OK);
        Assert.True(offer.GetProperty("canConfirm").GetBoolean(), offer.GetRawText());
        Assert.Equal(JsonSerializer.Serialize(type),offer.GetProperty("jobType").GetRawText());
        if(type==JobType.RecurringParttime)Assert.StartsWith("22:00",offer.GetProperty("startTime").GetString());
        var version = offer.GetProperty("impact").GetProperty("impactVersion").GetString();
        await JsonAsync(await client.PostAsJsonAsync($"/api/offers/{id}/confirm",new{impactVersion=version}),HttpStatusCode.OK);
        var replay = await JsonAsync(await client.PostAsJsonAsync($"/api/offers/{id}/confirm",new{impactVersion=version}),HttpStatusCode.OK);
        Assert.True(replay.GetProperty("isReplay").GetBoolean());
        await using var check = database.Context();
        var stored = (await check.Applications.FindAsync(id))!;
        Assert.Equal(ApplicationStatus.Confirmed,stored.Status);
        Assert.Equal(attached ? data.OriginalCv : null,stored.CvSnapshotUrl);
        Assert.Equal(3,await check.ApplicationStatusHistories.CountAsync(h=>h.ApplicationId==id));
        Assert.Equal(new[] { "NEW_APPLICATION", "APPLICATION_OFFERED", "OFFER_CONFIRMED" },
            await check.NotificationOutboxes.Where(h => h.ApplicationId == id)
                .OrderBy(h => h.Id).Select(h => h.EventType).ToArrayAsync());
        var finalRepository = new JobRepository(check);
        Assert.DoesNotContain(await finalRepository.GetActiveJobsAsync(), j => j.Id == data.JobId);
        Assert.False(Assert.Single(await finalRepository.GetFeaturedScoreInputsAsync(DateTime.UtcNow, data.JobId - 1, 1)).HasAvailableShift);
    }

    [ApplicationMySqlFact]
    public async Task RecruiterContactsAreRedactedInBothHttpResponsesUntilUnlocked()
    {
        await using var app = await HostAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var other = await database.SeedAsync();
        string otherRecruiter;
        await using (var db = database.Context()) otherRecruiter = (await db.Jobs.FindAsync(other.JobId))!.RecruiterId;
        foreach (var status in Enum.GetValues<ApplicationStatus>())
        {
            var data = await database.SeedAsync();
            string recruiter; long id;
            await using (var db = database.Context())
            {
                recruiter = (await db.Jobs.FindAsync(data.JobId))!.RecruiterId;
                (await db.Users.FindAsync(data.Owner))!.PhoneNumber = "0901234567";
                var row = new CampusJob.Domain.Entities.Application { JobId=data.JobId,JobTimeSlotId=data.FirstShift,JobSeekerId=data.Owner };
                row.MoveToTestStatus(status); db.Applications.Add(row); await db.SaveChangesAsync(); id=row.Id;
            }
            Authorize(client,recruiter,"RECRUITER");
            var list = await JsonAsync(await client.GetAsync($"/api/jobs/{data.JobId}/candidates"),HttpStatusCode.OK);
            var detail = await JsonAsync(await client.GetAsync($"/api/jobs/{data.JobId}/applications/{id}"),HttpStatusCode.OK);
            var summary = Assert.Single(list.GetProperty("items").EnumerateArray());
            var unlocked = status is ApplicationStatus.Confirmed or ApplicationStatus.Completed or ApplicationStatus.NoShow;
            foreach(var value in new[]{summary,detail})
            {
                Assert.Equal(unlocked ? data.Owner+"@example.test" : null,value.GetProperty("email").GetString());
                Assert.Equal(unlocked ? "0901234567" : null,value.GetProperty("phoneNumber").GetString());
            }
            Authorize(client,otherRecruiter,"RECRUITER");
            Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync($"/api/jobs/{data.JobId}/candidates")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync($"/api/jobs/{data.JobId}/applications/{id}")).StatusCode);
        }
    }

    [ApplicationMySqlTheory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    public async Task PublicScheduleFilterExcludesFilledTargetAndPagesOnlyApplicableJobs(JobType type)
    {
        var data=await database.SeedAsync();var other=await database.SeedAsync();
        var date=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var keyword="availability-"+Guid.NewGuid().ToString("N");
        await using(var db=database.Context())
        {
            var job=(await db.Jobs.FindAsync(data.JobId))!; job.JobType=type;job.Title=keyword;
            job.AiModerationStatus=JobAiModerationStatus.Approved;job.ManagerModerationStatus=JobManagerModerationStatus.Approved;
            job.ExpiredAtUtc=DateTime.UtcNow.AddDays(20);
            var first=(await db.JobTimeSlots.FindAsync(data.FirstShift))!;first.WorkDate=date;first.Vacancies=1;
            var second=(await db.JobTimeSlots.FindAsync(data.OverlappingShift))!;second.WorkDate=date.AddDays(1);second.Vacancies=1;
            db.JobTimeSlots.RemoveRange(await db.JobTimeSlots.Where(s=>s.JobId==job.Id&&s.Id!=first.Id&&s.Id!=second.Id).ToArrayAsync());
            long? groupId=null;
            if(type==JobType.RecurringParttime)
            {
                var group=new JobRecurringShift{JobId=job.Id,ShiftName="Full group",DaysOfWeek="["+((int)date.DayOfWeek==0?7:(int)date.DayOfWeek)+"]",StartDate=date,EndDate=date.AddDays(7),StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1};
                var next=date.AddDays(1);
                db.JobRecurringShifts.AddRange(group,new(){JobId=job.Id,ShiftName="Available group",DaysOfWeek="["+((int)next.DayOfWeek==0?7:(int)next.DayOfWeek)+"]",StartDate=date,EndDate=date.AddDays(7),StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1});
                await db.SaveChangesAsync();groupId=group.Id;
            }
            var row=new CampusJob.Domain.Entities.Application{JobId=job.Id,JobSeekerId=other.Owner,JobTimeSlotId=type==JobType.SpecificShift?first.Id:null,JobRecurringShiftId=groupId};
            row.MoveToTestStatus(ApplicationStatus.Completed);db.Applications.Add(row);await db.SaveChangesAsync();
        }
        await using var app=await HostAsync();using var client=new HttpClient{BaseAddress=new Uri(app.Urls.Single())};
        var blocked=await JsonAsync(await client.GetAsync($"/api/jobs?keyword={keyword}&workDate={date:yyyy-MM-dd}&pageSize=1"),HttpStatusCode.OK);
        Assert.Equal(0,blocked.GetProperty("totalCount").GetInt32());Assert.Empty(blocked.GetProperty("items").EnumerateArray());
        var available=await JsonAsync(await client.GetAsync($"/api/jobs?keyword={keyword}&workDate={date.AddDays(1):yyyy-MM-dd}&pageSize=1"),HttpStatusCode.OK);
        Assert.Equal(1,available.GetProperty("totalCount").GetInt32());
        Assert.Equal(date.AddDays(1).ToString("yyyy-MM-dd"),Assert.Single(available.GetProperty("items").EnumerateArray()).GetProperty("nextWorkDate").GetString());
        var unfiltered=await JsonAsync(await client.GetAsync($"/api/jobs?keyword={keyword}"),HttpStatusCode.OK);
        Assert.Equal(date.AddDays(1).ToString("yyyy-MM-dd"),Assert.Single(unfiltered.GetProperty("items").EnumerateArray()).GetProperty("nextWorkDate").GetString());
    }

    private static async Task<JsonElement> ApplyInBrowserAsync(string api,string token,string owner,long job)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while(directory is not null && !Directory.Exists(Path.Combine(directory.FullName,"CampusJob_FrontEnd_Web")))directory=directory.Parent;
        Assert.NotNull(directory);
        var process = new Process { StartInfo = new ProcessStartInfo("node") { WorkingDirectory=Path.Combine(directory!.FullName,"CampusJob_FrontEnd_Web"),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true } };
        process.StartInfo.ArgumentList.Add("tests/real-recruitment-browser.mjs");
        process.StartInfo.Environment["CAMPUSJOB_BROWSER_API"]=api;
        process.StartInfo.Environment["CAMPUSJOB_BROWSER_TOKEN"]=token;
        process.StartInfo.Environment["CAMPUSJOB_BROWSER_OWNER"]=owner;
        process.StartInfo.Environment["CAMPUSJOB_BROWSER_JOB"]=job.ToString();
        process.Start(); var output=process.StandardOutput.ReadToEndAsync(); var error=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try { await process.WaitForExitAsync(timeout.Token); }
        finally { if(!process.HasExited)process.Kill(true); }
        Assert.True(process.ExitCode==0,await error);
        return JsonDocument.Parse(await output).RootElement.Clone();
    }

    private async Task<WebApplication> HostAsync()
    {
        var builder=WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,0));
        builder.Host.UseDefaultServiceProvider(o=>o.ValidateOnBuild=false);
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?>{["Jwt:SecretKey"]=Key,["Jwt:Issuer"]="recruitment-tests",["Jwt:Audience"]="recruitment-tests"});
        builder.Services.AddControllers().AddApplicationPart(typeof(JobsController).Assembly).AddControllersAsServices();
        builder.Services.AddApplication(); builder.Services.AddJwtAuthentication(builder.Configuration); builder.Services.AddTestJwtSession(); builder.Services.AddCustomAuthorization();
        builder.Services.AddHttpContextAccessor(); builder.Services.AddScoped<ICurrentUser,CurrentUser>();
        builder.Services.AddScoped(_=>database.Context()); builder.Services.AddScoped<IJobRepository,JobRepository>();
        builder.Services.AddScoped<ICandidateScoringSettingsRepository, CandidateScoringSettingsRepository>();
        builder.Services.AddScoped<IApplicationRepository,ApplicationRepository>(); builder.Services.AddScoped<IUserRepository,UserRepository>();
        builder.Services.AddScoped<IShiftRepository,ShiftRepository>(); builder.Services.AddScoped<IJobSeekerCvRepository,JobSeekerCvRepository>();
        builder.Services.AddScoped<IUnitOfWork,EfUnitOfWork>(); builder.Services.AddSingleton<IClock,Clock>();
        builder.Services.AddSingleton<IProtectedDocumentStorage>(new CloudinaryProtectedDocumentStorage(Options.Create(new CloudinaryCvStorageOptions{CloudName="test-cloud",ApiKey="test-key",ApiSecret="dummy-secret"}),new Clock()));
        builder.Services.AddTransient(sp=>new JobsController(null!,null!,null!,null!,null!,null!,
            sp.GetRequiredService<GetJobDetailHandler>(),sp.GetRequiredService<GetFeaturedJobsHandler>(),
            sp.GetRequiredService<GetJobCandidatesHandler>(),sp.GetRequiredService<GetRecruiterCandidateDetailHandler>(),null!,
            sp.GetRequiredService<SendJobOfferHandler>(),null!,null!,null!,null!,sp.GetRequiredService<GetJobsListHandler>(),null!,null!,null!));
        var app=builder.Build(); app.UseMiddleware<ExceptionHandlingMiddleware>();app.UseAuthentication();app.UseAuthorization();app.MapControllers();
        await app.StartAsync();return app;
    }
    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response,HttpStatusCode expected)
    {
        var text=await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode==expected,$"Expected {expected}, received {response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }
    private static void Authorize(HttpClient client,string owner,string role)
    {
        var token=new JwtSecurityToken("recruitment-tests","recruitment-tests",TestJwtSessionHelper.CreateClaims(owner,role),
            DateTime.UtcNow.AddMinutes(-1),DateTime.UtcNow.AddMinutes(15),new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",new JwtSecurityTokenHandler().WriteToken(token));
    }
    private sealed class Clock:IClock { public DateTime UtcNow=>DateTime.UtcNow; }
}
