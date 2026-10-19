using CampusJob.API.Extensions;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class SelfIntroductionDependencyInjectionTests
{
    [Fact]
    public void AddCampusJobServices_ShouldRegisterSelfIntroductionDependencies()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MyCnn"] =
                    "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;"
            })
            .Build();

        services.AddLogging();
        services.AddCampusJobServices(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService<UpdateSelfIntroductionValidator>());
        Assert.NotNull(scope.ServiceProvider.GetService<UpdateSelfIntroductionHandler>());
    }
}
