using System.Net;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public partial class MyApplicationHistoryTests
{
    [Fact]
    public async Task JobFilterPreservesHiddenWithdrawnHistoryAndNeverUsesQueryOwner()
    {
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            (await db.Applications.FindAsync(1L))!.MoveToTestStatus(ApplicationStatus.Withdrawn);
            await db.SaveChangesAsync();
        }
        Authenticate("seeker-a");
        using var first = await GetPageAsync("?jobId=1&pageSize=1&jobSeekerId=seeker-b");
        Assert.Equal(2, first.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(new long[] { 2 }, Ids(first));
        using var second = await GetPageAsync("?jobId=1&pageSize=1&pageNumber=2");
        Assert.Equal(new long[] { 1 }, Ids(second));
        Assert.Equal((int)ApplicationStatus.Withdrawn, second.RootElement.GetProperty("items")[0].GetProperty("status").GetInt32());
        Authenticate("seeker-b");
        using var other = await GetPageAsync("?jobId=1&jobSeekerId=seeker-a");
        Assert.Equal(0, other.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task JobFilterRejectsInvalidIdentifiers(string jobId)
    {
        Authenticate("seeker-a");
        using var response = await _client.GetAsync("/api/applications/my-applications?jobId=" + jobId);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
