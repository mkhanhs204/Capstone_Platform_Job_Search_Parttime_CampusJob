using Microsoft.Extensions.Configuration.Json;

namespace CampusJob.API.Configuration;

public static class LocalBackupConfiguration
{
    public static WebApplicationBuilder AddLocalBackupConfiguration(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment()) return builder;

        // Keep user secrets, environment variables and command-line arguments above this local file.
        var sources = builder.Configuration.Sources;
        var insertAt = 0;
        for (var index = 0; index < sources.Count; index++)
        {
            if (sources[index] is JsonConfigurationSource { Path: "appsettings.Development.json" })
                insertAt = index + 1;
        }
        sources.Insert(insertAt, new JsonConfigurationSource
        {
            FileProvider = builder.Environment.ContentRootFileProvider,
            Path = "appsettings.local.json",
            Optional = true,
            ReloadOnChange = false
        });
        sources.Insert(insertAt + 1, new JsonConfigurationSource
        {
            FileProvider = builder.Environment.ContentRootFileProvider,
            Path = "appsettings.Backup.local.json",
            Optional = true,
            ReloadOnChange = false
        });
        return builder;
    }
}
