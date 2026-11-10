using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperience;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperiences;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class WorkExperienceHandlerTests
{
    private static readonly DateOnly Start = new(2025, 1, 1);
    private static readonly DateTime Now = new(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateAndUpdateNormalizeTextRotateVersionAndPreserveCreationTime()
    {
        var fixture = new Fixture();
        var created = (await fixture.Create.HandleAsync(Valid() with { Role = "  Barista  ", Organization = " Cafe ",
            RecurringShift = "  Weekends  ", Description = "  Service  " })).Value;
        Assert.Equal("Barista", created.Role);
        Assert.Equal("Cafe", created.Organization);
        Assert.Equal("Weekends", created.RecurringShift);
        Assert.Equal("Service", created.Description);
        Assert.Equal("owner", fixture.Repository.Item!.JobSeekerId);
        Assert.NotEqual(Guid.Empty, created.Version);
        Assert.Equal(Now, created.CreatedAtUtc);
        fixture.Time.Value = Now.AddDays(1);
        var updated = (await fixture.Update.HandleAsync(created.Id, new("Waiter", "Cafe", EmploymentType.PartTime,
            Start, new DateOnly(2025, 6, 1), false, created.Version, " ", ""))).Value;
        Assert.Equal(created.CreatedAtUtc, updated.CreatedAtUtc);
        Assert.Equal(fixture.Time.Value, updated.UpdatedAtUtc);
        Assert.NotEqual(created.Version, updated.Version);
        Assert.False(updated.IsCurrent);
        Assert.Null(updated.RecurringShift);
        Assert.Null(updated.Description);
        Assert.Equal(2, fixture.Unit.Saves);
    }

    public static IEnumerable<object[]> InvalidPayloads()
    {
        yield return [Valid() with { Role = null }, ErrorCode.WorkExperienceRoleInvalid];
        yield return [Valid() with { Role = "  " }, ErrorCode.WorkExperienceRoleInvalid];
        yield return [Valid() with { Role = new string('a', 151) }, ErrorCode.WorkExperienceRoleInvalid];
        yield return [Valid() with { Organization = null }, ErrorCode.WorkExperienceOrganizationInvalid];
        yield return [Valid() with { Organization = " " }, ErrorCode.WorkExperienceOrganizationInvalid];
        yield return [Valid() with { Organization = new string('a', 201) }, ErrorCode.WorkExperienceOrganizationInvalid];
        yield return [Valid() with { EmploymentType = null }, ErrorCode.WorkExperienceEmploymentTypeInvalid];
        yield return [Valid() with { EmploymentType = (EmploymentType)999 }, ErrorCode.WorkExperienceEmploymentTypeInvalid];
        yield return [Valid() with { StartDate = null }, ErrorCode.WorkExperiencePeriodInvalid];
        yield return [Valid() with { StartDate = default(DateOnly) }, ErrorCode.WorkExperiencePeriodInvalid];
        yield return [Valid() with { EndDate = Start }, ErrorCode.WorkExperiencePeriodInvalid];
        yield return [Valid() with { IsCurrent = false }, ErrorCode.WorkExperiencePeriodInvalid];
        yield return [Valid() with { IsCurrent = false, EndDate = Start.AddDays(-1) }, ErrorCode.WorkExperiencePeriodInvalid];
        yield return [Valid() with { RecurringShift = new string('a', 501) }, ErrorCode.WorkExperienceTextTooLong];
        yield return [Valid() with { Description = new string('a', 2001) }, ErrorCode.WorkExperienceTextTooLong];
    }

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public async Task InvalidCreateAndUpdateDoNotReadOrWritePersistence(CreateWorkExperienceCommand command, ErrorCode expected)
    {
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Create.HandleAsync(command));
        Assert.Same(expected, error.ErrorCode);
        error = await Assert.ThrowsAsync<AppException>(() => fixture.Update.HandleAsync(1,
            new(command.Role, command.Organization, command.EmploymentType, command.StartDate,
                command.EndDate, command.IsCurrent, Guid.NewGuid(), command.RecurringShift, command.Description)));
        Assert.Same(expected, error.ErrorCode);
        Assert.Equal(0, fixture.ProfileReads);
        Assert.Equal(0, fixture.Repository.Reads);
        Assert.Null(fixture.Repository.Item);
        Assert.Equal(0, fixture.Unit.Saves);
    }

    [Fact]
    public async Task EqualDatesMaximumLengthsAndFutureDatesAreAccepted()
    {
        var fixture = new Fixture();
        var result = await fixture.Create.HandleAsync(Valid() with { Role = new string('a', 150),
            Organization = new string('a', 200), StartDate = new DateOnly(2030, 1, 1), EndDate = new DateOnly(2030, 1, 1),
            IsCurrent = false, RecurringShift = new string('a', 500), Description = new string('a', 2000) });
        Assert.Equal(result.Value.StartDate, result.Value.EndDate);
        Assert.Equal(1, fixture.Unit.Saves);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("owner", false)]
    [InlineData(null, true)]
    [InlineData(" ", true)]
    public async Task EveryHandlerRequiresIdentityBeforePersistence(string? owner, bool authenticated)
    {
        var fixture = new Fixture(new User(owner, authenticated));
        Func<Task>[] operations = [
            () => fixture.Create.HandleAsync(Valid()),
            () => fixture.Update.HandleAsync(1, new("Role", "Org", EmploymentType.Other, Start, null, true, Guid.NewGuid())),
            () => fixture.Delete.HandleAsync(new(1, Guid.NewGuid())),
            () => fixture.Get.HandleAsync(new(1)),
            () => fixture.List.HandleAsync(new())
        ];
        foreach (var operation in operations)
            Assert.Same(ErrorCode.AuthenticationRequired, (await Assert.ThrowsAsync<AppException>(operation)).ErrorCode);
        Assert.Equal(0, fixture.ProfileReads);
        Assert.Equal(0, fixture.Repository.Reads);
        Assert.Equal(0, fixture.Unit.Saves);
    }

    [Fact]
    public async Task MissingProfileDoesNotCreateOrReturnAnEmptySuccessfulList()
    {
        var fixture = new Fixture { ProfileExists = false };
        Assert.Same(ErrorCode.JobSeekerNotFound, (await Assert.ThrowsAsync<AppException>(() => fixture.Create.HandleAsync(Valid()))).ErrorCode);
        Assert.Same(ErrorCode.JobSeekerNotFound, (await Assert.ThrowsAsync<AppException>(() => fixture.List.HandleAsync(new()))).ErrorCode);
        Assert.Null(fixture.Repository.Item);
        Assert.Equal(0, fixture.Unit.Saves);
    }

    [Fact]
    public async Task ForeignAndMissingRecordsAreNotFoundForReadUpdateAndDelete()
    {
        var fixture = new Fixture();
        fixture.Repository.Item = JobSeekerWorkExperience.Create("someone-else", "Role", "Org", EmploymentType.Other, Start, null, true, null, null, Now);
        fixture.Repository.Item.Id = 1;
        var version = fixture.Repository.Item.Version;
        Assert.Same(ErrorCode.WorkExperienceNotFound, (await Assert.ThrowsAsync<AppException>(() => fixture.Get.HandleAsync(new(1)))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceNotFound, (await Assert.ThrowsAsync<AppException>(() => fixture.Update.HandleAsync(1,
            new("Role", "Org", EmploymentType.Other, Start, null, true, version)))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceNotFound, (await Assert.ThrowsAsync<AppException>(() => fixture.Delete.HandleAsync(new(1, version)))).ErrorCode);
        Assert.Equal(0, fixture.Unit.Saves);
        Assert.Equal("someone-else", fixture.Repository.Item.JobSeekerId);
    }

    [Fact]
    public async Task StaleVersionsCannotOverwriteOrDeleteAndLatestVersionCanDelete()
    {
        var fixture = new Fixture();
        var created = (await fixture.Create.HandleAsync(Valid())).Value;
        var updated = (await fixture.Update.HandleAsync(created.Id, new("New role", "Org", EmploymentType.FullTime, Start, null, true, created.Version))).Value;
        Assert.Same(ErrorCode.ConcurrencyConflict, (await Assert.ThrowsAsync<AppException>(() => fixture.Update.HandleAsync(created.Id,
            new("Stale", "Org", EmploymentType.Other, Start, null, true, created.Version)))).ErrorCode);
        Assert.Same(ErrorCode.ConcurrencyConflict, (await Assert.ThrowsAsync<AppException>(() => fixture.Delete.HandleAsync(new(created.Id, created.Version)))).ErrorCode);
        Assert.Equal("New role", fixture.Repository.Item!.Role);
        await fixture.Delete.HandleAsync(new(created.Id, updated.Version));
        Assert.Null(fixture.Repository.Item);
        Assert.Equal(3, fixture.Unit.Saves);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public async Task InvalidPaginationDoesNotReachDatabase(int page, int size)
    {
        var fixture = new Fixture();
        Assert.Same(ErrorCode.WorkExperiencePaginationInvalid,
            (await Assert.ThrowsAsync<AppException>(() => fixture.List.HandleAsync(new(page, size)))).ErrorCode);
        Assert.Equal(0, fixture.ProfileReads);
    }

    [Fact]
    public async Task MissingVersionAndInvalidIdAreRejected()
    {
        var fixture = new Fixture();
        Assert.Same(ErrorCode.WorkExperienceVersionRequired, (await Assert.ThrowsAsync<AppException>(() => fixture.Delete.HandleAsync(new(1, Guid.Empty)))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceVersionRequired, (await Assert.ThrowsAsync<AppException>(() => fixture.Update.HandleAsync(1,
            new("Role", "Org", EmploymentType.Other, Start, null, true, Guid.Empty)))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceIdInvalid, (await Assert.ThrowsAsync<AppException>(() => fixture.Get.HandleAsync(new(0)))).ErrorCode);
        Assert.Equal(0, fixture.Repository.Reads);
    }

    private static CreateWorkExperienceCommand Valid() => new("Role", "Org", EmploymentType.PartTime, Start, null, true);
    private sealed record User(string? UserId = "owner", bool IsAuthenticated = true) : ICurrentUser
    { public string? Email => null; public string? Role => "JOBSEEKER"; }
    private sealed class Clock : IClock { public DateTime Value = Now; public DateTime UtcNow => Value; }
    private sealed class Unit : IUnitOfWork
    {
        public int Saves;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(++Saves);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class Repository : IJobSeekerWorkExperienceRepository
    {
        public JobSeekerWorkExperience? Item;
        public int Reads;
        public void Add(JobSeekerWorkExperience experience) { experience.Id = 1; Item = experience; }
        public void Remove(JobSeekerWorkExperience experience) { Assert.Same(Item, experience); Item = null; }
        public Task<JobSeekerWorkExperience?> GetOwnedForUpdateAsync(string owner, long id, CancellationToken cancellationToken = default) => GetOwnedAsync(owner, id, true, cancellationToken);
        public Task<JobSeekerWorkExperience?> GetOwnedAsync(string owner, long id, bool tracking, CancellationToken cancellationToken = default)
        { Reads++; return Task.FromResult(Item?.JobSeekerId == owner && Item.Id == id ? Item : null); }
        public Task<(IReadOnlyCollection<JobSeekerWorkExperience> Items, int TotalCount)> ListOwnedAsync(string owner, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        { Reads++; IReadOnlyCollection<JobSeekerWorkExperience> items = Item?.JobSeekerId == owner ? [Item] : []; return Task.FromResult((items, items.Count)); }
    }
    private sealed class Fixture
    {
        public Repository Repository = new(); public Unit Unit = new(); public Clock Time = new();
        public int ProfileReads; public bool ProfileExists = true;
        public CreateWorkExperienceHandler Create; public UpdateWorkExperienceHandler Update; public DeleteWorkExperienceHandler Delete;
        public GetMyWorkExperienceHandler Get; public GetMyWorkExperiencesHandler List;
        public Fixture(ICurrentUser? user = null)
        {
            user ??= new User();
            var profiles = MediaTestRepositoryProxy.Create<IJobSeekerRepository>((method, args) =>
            { Assert.Equal(nameof(IJobSeekerRepository.ExistsAsync), method.Name); Assert.Equal("owner", args![0]); ProfileReads++; return Task.FromResult(ProfileExists); });
            var validator = new WorkExperienceValidator();
            Create = new(user, profiles, Repository, Unit, Time, validator);
            Update = new(user, Repository, Unit, Time, validator);
            Delete = new(user, Repository, Unit, validator,
                MediaTestRepositoryProxy.Create<IWorkExperienceEvidenceRepository>((_, _) => throw new NotSupportedException()), Time);
            Get = new(user, Repository, validator);
            List = new(user, profiles, Repository);
        }
    }
}
