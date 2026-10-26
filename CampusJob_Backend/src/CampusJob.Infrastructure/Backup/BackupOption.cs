using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Backup
{
    public sealed class BackupOption
    {
        public bool Enabled { get; set; }

        public string MySqlDumpPath { get; set; } = string.Empty;
        public string CredentialsFile { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public string StorageDirectory { get; set; } = string.Empty;

        public int TimeoutMinutes { get; set; } = 20;
        public int LeaseMinutes { get; set; } = 30;

        public bool AutomaticEnabled { get; set; }
        public int DailyHourVietnam { get; set; } = 2;
    }
}
