using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferInbox_RealMySqlProjectsOwnerCompanyAndConfirmedConflictWithoutTrackingOrWrites()
    {
        var owner = await database.SeedAsync();
        var other = await database.SeedAsync();
        long id;
        await using (var seed = database.Context())
        {
            id = (await Apply(seed, owner).HandleAsync(new(owner.FirstShift, AiScreeningConsent: true))).Value;
            var item = (await seed.Applications.FindAsync(id))!;
            item.MoveToTestStatus(ApplicationStatus.Offered);
            item.OfferedAtUtc = ApplicationMySqlTestDatabase.Now;
            item.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(12);
            var job = (await seed.Jobs.FindAsync(owner.JobId))!;
            job.IsHidden = true;
            job.Status = JobStatus.Expired;
            var assignment = new JobApplication { JobSeekerId = owner.Owner, JobId = owner.JobId, JobTimeSlotId = owner.OverlappingShift };
            assignment.ChangeStatus(ApplicationStatus.Confirmed, ApplicationMySqlTestDatabase.Now, ApplicationTransitionFlow.DirectAssignment);
            seed.Applications.Add(assignment);
            var foreign = new JobApplication { JobSeekerId = other.Owner, JobId = other.JobId, JobTimeSlotId = other.FirstShift,
                OfferedAtUtc = ApplicationMySqlTestDatabase.Now, OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(12) };
            foreign.MoveToTestStatus(ApplicationStatus.Offered);
            seed.Applications.Add(foreign);
            await seed.SaveChangesAsync();
        }
        await using var context = database.Context();
        var repository = new ApplicationRepository(context);
        var rows = await repository.GetMyOffersPagedAsync(owner.Owner, null, 1, 20);
        Assert.Equal(1, rows.TotalCount);
        var row = Assert.Single(rows.Items);
        Assert.Equal(id, row.Application.Id);
        Assert.True(row.HasConfirmedShiftConflict);
        Assert.Equal("Test company", row.Application.Job.Recruiter.CompanyName);
        Assert.Equal(TimeSpan.FromHours(8), row.Application.JobTimeSlot.StartTime);
        Assert.Empty(context.ChangeTracker.Entries());
        var response = await new GetMyJobOffersHandler(repository, new Actor(owner.Owner), new UserRepository(context), new Clock()).HandleAsync(new());
        var dto = Assert.Single(response.Value.Items);
        Assert.False(dto.CanConfirm);
        Assert.True(dto.CanDecline);
        Assert.True(dto.HasValidOfferTerms);
        Assert.Equal(ApplicationStatus.Offered, dto.Status);
        Assert.Equal(1, await context.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
        await AssertOfferEventsAsync(context, id);
        Assert.False(await context.Notifications.AnyAsync(item => item.UserId == owner.Owner));
    }

    [ApplicationMySqlFact]
    public async Task OfferInbox_RealExpiredWindowIsReportedWithoutChangingPersistedOfferedState()
    {
        var scenario = await database.SeedAsync();
        long id;
        await using (var seed = database.Context())
        {
            id = (await Apply(seed, scenario).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true))).Value;
            var item = (await seed.Applications.FindAsync(id))!;
            item.MoveToTestStatus(ApplicationStatus.Offered);
            item.OfferedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(-12);
            item.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now;
            await seed.SaveChangesAsync();
        }
        await using var read = database.Context();
        var result = await new GetMyJobOffersHandler(new ApplicationRepository(read), new Actor(scenario.Owner),
            new UserRepository(read), new Clock()).HandleAsync(new());
        var dto = Assert.Single(result.Value.Items);
        Assert.True(dto.IsExpired);
        Assert.False(dto.CanConfirm);
        Assert.False(dto.CanDecline);
        Assert.Equal(ApplicationStatus.Offered, (await read.Applications.FindAsync(id))!.Status);
        Assert.Equal(1, await read.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
    }
}
