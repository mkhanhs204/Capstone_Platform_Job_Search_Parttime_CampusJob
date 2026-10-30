namespace CampusJob.Infrastructure.Restore;

public sealed class RestoreOption
{
    public bool Enabled { get; set; }

    public string MySqlClientPath { get; set; } = string.Empty;
    public string CredentialsFile { get; set; } = string.Empty;
    public string BackupDirectory { get; set; } = string.Empty;

    public int TimeoutMinutes { get; set; } = 60;
}
