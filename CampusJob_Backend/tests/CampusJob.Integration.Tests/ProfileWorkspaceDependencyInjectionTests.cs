using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class ProfileWorkspaceDependencyInjectionTests
{
    [Fact]
    public void AddCampusJobServices_ShouldRegisterProfileWorkspaceDependencies()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MyCnn"] = "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;"
            })
            .Build();

        services.AddLogging();
        services.AddCampusJobServices(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService<ICurrentUser>());
        Assert.NotNull(scope.ServiceProvider.GetService<GetMyProfileWorkspaceHandler>());
    }
}
