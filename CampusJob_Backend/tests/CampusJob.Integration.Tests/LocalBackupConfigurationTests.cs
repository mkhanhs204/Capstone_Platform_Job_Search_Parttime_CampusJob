using CampusJob.API.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CampusJob.Integration.Tests;

public sealed class LocalBackupConfigurationTests
{
    [Theory]
    [InlineData("Development", "local")]
    [InlineData("Production", "shared")]
    public void LocalSettings_AreAppliedOnlyInDevelopment(string environment, string expected)
    {
        WithSettings(directory =>
        {
            var builder = Builder(directory, environment);
            builder.AddLocalBackupConfiguration();
            Assert.Equal(expected, builder.Configuration["Backup:DatabaseName"]);
        });
    }

    [Fact]
    public void LocalSettings_DoNotOverrideHigherPriorityConfiguration()
    {
        WithSettings(directory =>
        {
            var builder = Builder(directory, Environments.Development);
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Backup:DatabaseName"] = "higher-priority"
            });
            builder.AddLocalBackupConfiguration();
            Assert.Equal("higher-priority", builder.Configuration["Backup:DatabaseName"]);
        });
    }

    private static WebApplicationBuilder Builder(string directory, string environment) =>
        WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = directory, EnvironmentName = environment, Args = [] });

    private static void WithSettings(Action<string> assertion)
    {
        var directory = Path.Combine(Path.GetTempPath(), "campusjob-local-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "appsettings.json"), "{\"Backup\":{\"DatabaseName\":\"shared\"}}");
            File.WriteAllText(Path.Combine(directory, "appsettings.Backup.local.json"), "{\"Backup\":{\"DatabaseName\":\"local\"}}");
            assertion(directory);
        }
        finally
        {
            File.Delete(Path.Combine(directory, "appsettings.json"));
            File.Delete(Path.Combine(directory, "appsettings.Backup.local.json"));
            Directory.Delete(directory);
        }
    }
}
