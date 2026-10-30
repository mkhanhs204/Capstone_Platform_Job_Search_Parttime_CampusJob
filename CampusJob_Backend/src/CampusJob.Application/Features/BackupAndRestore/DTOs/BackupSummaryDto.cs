namespace CampusJob.Application.Features.BackupAndRestore.DTOs;

public sealed record BackupSummaryDto(int TotalBackups, int CompletedBackups, int PendingBackups,
    bool HasRunningOperations, BackupHistoryDto? LatestBackup, RestoreHistoryDto? LatestRestore,
    DateTimeOffset GeneratedAtUtc);
