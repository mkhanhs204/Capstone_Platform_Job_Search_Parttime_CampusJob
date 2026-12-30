using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

/// <summary>Xếp ca 2 theo mong muốn đã khai (BR-JNY-45 đến 47) và quyền xem ca của mình (BR-JNY-51).</summary>
public sealed partial class SuggestSecondShiftHandlerTests
{
    private const int Wanted = 7;
    private const int Unwanted = 8;

    private static Job Offer(long id, int category, decimal salary = 35_000m, double lng = 105.79)
    {
        var job = Second(id, 18, 21, lng);
        job.CategoryId = category;
        job.Salary = salary;
        return job;
    }

    private static void Wants(Harness harness, int? category = Wanted, decimal? salary = 30_000m)
    {
        if (category is { } id) harness.Categories.Add(new JobSeekerPreferredCategory { JobSeekerId = "seeker", CategoryId = id });
        if (salary is not null) harness.Preference = new JobSeekerPreference { JobSeekerId = "seeker", ExpectedSalaryMin = salary };
    }

    [Fact]
    public async Task AFartherJobThatSuitsRanksAboveANearerOneThatDoesNot()
    {
        var h = new Harness(First(), Offer(2, Unwanted, lng: 105.781), Offer(3, Wanted, lng: 105.80));
        h.Routes.MinutesByLongitude = lng => lng > 105.79 ? 40 : 2;
        Wants(h);

        var response = await h.RunAsync();

        Assert.Equal(new long[] { 3, 2 }, response.Suggestions.Select(x => x.JobId));
        Assert.Equal(new[] { "MATCH", "OTHER" }, response.Suggestions.Select(x => x.FitGroup));
        Assert.Equal(new[] { "Đúng ngành bạn chọn", "Đạt lương mong muốn" }, response.Suggestions[0].FitReasons);
        Assert.Equal(new[] { "Khác ngành bạn chọn", "Đạt lương mong muốn" }, response.Suggestions[1].FitReasons);
    }

    [Fact]
    public async Task PayBelowTheWantedRateOrNotStatedIsNotAMatch()
    {
        var h = new Harness(First(), Offer(2, Wanted, 25_000m), Offer(3, Wanted, 0m), Offer(4, Wanted, 30_000m));
        Wants(h);

        var response = await h.RunAsync();

        Assert.Equal(4, response.Suggestions[0].JobId);
        Assert.Equal("MATCH", response.Suggestions[0].FitGroup);
        var byJob = response.Suggestions.ToDictionary(x => x.JobId);
        Assert.Equal(("OTHER", "Thấp hơn lương mong muốn"), (byJob[2].FitGroup, byJob[2].FitReasons![1]));
        Assert.Equal(("OTHER", "Chưa rõ lương theo giờ"), (byJob[3].FitGroup, byJob[3].FitReasons![1]));
    }

    [Theory]
    [InlineData(Wanted, null, "Đúng ngành bạn chọn")]
    [InlineData(null, 30_000, "Đạt lương mong muốn")]
    public async Task OnlyWhatTheSeekerStatedIsJudged(int? category, int? salary, string reason)
    {
        var h = new Harness(First(), Offer(2, Wanted));
        Wants(h, category, salary);

        var item = Assert.Single((await h.RunAsync()).Suggestions);

        Assert.Equal("MATCH", item.FitGroup);
        Assert.Equal(reason, Assert.Single(item.FitReasons!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GuestsAndSeekersWithoutPreferencesKeepTheTravelOrder(bool signedIn)
    {
        var h = new Harness(First(), Offer(2, Unwanted, lng: 105.781), Offer(3, Wanted, lng: 105.80)) { SignedIn = signedIn };
        h.Routes.MinutesByLongitude = lng => lng > 105.79 ? 40 : 2;

        var response = await h.RunAsync();

        Assert.Equal(new long[] { 2, 3 }, response.Suggestions.Select(x => x.JobId));
        Assert.All(response.Suggestions, x => Assert.True(x.FitGroup is null && x.FitReasons is null));
    }

    [Fact]
    public async Task ASuitablePlaceFarAwayIsNotCutBeforeItIsJudged()
    {
        var jobs = Enumerable.Range(2, 30)
            .Select(id => Offer(id, id == 31 ? Wanted : Unwanted, lng: 105.78 + id * 0.0005))
            .ToArray();
        var h = new Harness([First(), .. jobs]);
        Wants(h);

        var response = await h.RunAsync(home: Home);

        Assert.Equal(19, h.Routes.ReturnSources);
        Assert.Equal(31, response.Suggestions[0].JobId);
    }

    [Fact]
    public async Task AClosedFirstShiftStillGetsSuggestionsOnlyForItsHolder()
    {
        var closed = First();
        closed.Status = JobStatus.Closed;
        var h = new Harness(closed, Second(2, 18, 21));
        var other = await h.RunAsync();
        Assert.Equal(("NOT_SUPPORTED", "Không tìm thấy tin tuyển dụng."), (other.Status, other.StatusText));

        h.Applications.Add(Applied(1, 1001, ApplicationStatus.Offered, Today, 13, 17));

        Assert.Equal("OK", (await h.RunAsync()).Status);
    }

    [Fact]
    public async Task ARejectedApplicationNoLongerOpensAFilledFirstShift()
    {
        var h = new Harness(First(vacancies: 0), Second(2, 18, 21));
        h.Applications.Add(Applied(1, 1001, ApplicationStatus.Rejected, Today, 13, 17));

        Assert.Equal("NOT_SUPPORTED", (await h.RunAsync()).Status);
    }

    [Fact]
    public async Task TheHolderCanCheckTheWeekAfterTheFirstPostingCloses()
    {
        var first = Weekly(1, "[1,2]", 8, 16);
        first.Status = JobStatus.Closed;
        var row = new CampusJob.Domain.Entities.Application { JobId = 1, JobSeekerId = "seeker", JobRecurringShiftId = 10 };
        typeof(CampusJob.Domain.Entities.Application).GetProperty("Status")!.SetValue(row, ApplicationStatus.Confirmed);
        var calls = new List<string>();
        var handler = new CampusJob.Application.Features.Journeys.Queries.CheckWeeklyPair.CheckWeeklyPairHandler(
            new Discovery([first, Weekly(2, "[1,2]", 17, 21)]),
            new FakeRoutes { MinutesBetween = (_, _) => 10 },
            new FakeTraffic(10),
            Fake<CampusJob.Application.Abstractions.Persistence.IApplicationRepository>.Of(calls, ("GetSeekerApplicationsAsync",
                () => Task.FromResult<IReadOnlyList<CampusJob.Domain.Entities.Application>>([row]))),
            Fake<CampusJob.Application.Abstractions.Persistence.IJobSeekerRepository>.Of(calls,
                ("GetWeeklySchedulesWithSlotsAsync", () => Task.FromResult<IReadOnlyList<JobSeekerSchedule>>([])),
                ("GetUpComingSpecificBusyDateAsync", () => Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>([]))),
            Fake<CampusJob.Application.Abstractions.Persistence.IUserRepository>.Of(calls, ("GetByIdWithRoleAsync",
                () => Task.FromResult<User?>(new User
                {
                    Id = "seeker", AccountStatus = AccountStatus.Active, Role = new Role { Name = "JOBSEEKER" }
                }))),
            new CurrentUser(true),
            new Clock());

        var response = await handler.HandleAsync(new CampusJob.Application.Features.Journeys.DTOs.WeeklyCheckRequest(
            new CampusJob.Application.Features.Journeys.DTOs.FirstShiftInputDto(1, "recurring:10", Today),
            new CampusJob.Application.Features.Journeys.DTOs.SecondShiftRefDto(2, "recurring:20")));

        Assert.NotEmpty(response.Value.Days);
    }
}
