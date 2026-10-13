using System.Reflection;
using Xunit;

namespace CampusJob.Architecture.Tests;

public class CleanArchitectureTests
{
    private const string DomainNamespace = "CampusJob.Domain";
    private const string ApplicationNamespace = "CampusJob.Application";
    private const string InfrastructureNamespace = "CampusJob.Infrastructure";
    private const string ApiNamespace = "CampusJob.API";

    [Fact]
    public void Domain_ShouldNotHaveDependencyOnOtherProjects()
    {
        var domainAssembly = typeof(CampusJob.Domain.Entities.Job).Assembly;
        var referencedAssemblies = domainAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain(ApplicationNamespace, referencedAssemblies);
        Assert.DoesNotContain(InfrastructureNamespace, referencedAssemblies);
        Assert.DoesNotContain(ApiNamespace, referencedAssemblies);
    }

    [Fact]
    public void Application_ShouldNotHaveDependencyOnInfrastructureOrApi()
    {
        var applicationAssembly = typeof(CampusJob.Application.DependencyInjection).Assembly;
        var referencedAssemblies = applicationAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain(InfrastructureNamespace, referencedAssemblies);
        Assert.DoesNotContain(ApiNamespace, referencedAssemblies);
    }
}
