using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.DTOs
{
    public sealed class RestoreHistoryDto
    {
        public long Id { get; set; }
        public long BackupId { get; set; }
        public string? BackupName { get; set; }
        public string? Status { get; set; }
        public string? RequestedByUserId { get; set; }
        public string? Reason { get; set; }
        public DateTimeOffset RequestedAtUtc { get; set; }
        public DateTimeOffset? StartedAtUtc { get; set; }
        public DateTimeOffset? CompletedAtUtc { get; set; }
        public string? TargetDatabase { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
