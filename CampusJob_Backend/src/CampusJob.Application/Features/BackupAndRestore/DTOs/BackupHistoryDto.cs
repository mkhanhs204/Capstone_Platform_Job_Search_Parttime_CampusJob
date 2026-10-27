using System;

namespace CampusJob.Application.Features.BackupAndRestore.DTOs
{
    public sealed class BackupHistoryDto
    {
        public long Id { get; init; }
        public string BackupName { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;

        public string? RequestedByUserId { get; init; }
        public string? Reason { get; init; }

        public DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset? StartedAtUtc { get; init; }
        public DateTimeOffset? CompletedAtUtc { get; init; }

        public long? SizeBytes { get; init; }
        public string? Sha256 { get; init; }

        public string? ErrorMessage { get; init; }
        public int AttemptCount { get; init; }
    }
}
