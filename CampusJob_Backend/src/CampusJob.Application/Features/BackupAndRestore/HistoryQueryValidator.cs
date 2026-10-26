using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.Queries;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;

namespace CampusJob.Application.Features.BackupAndRestore;

public sealed class HistoryQueryValidator
{
    public void Validate(HistoryQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, string[]>();

        if (query.Limit is < 1 or > 100)
            errors[nameof(query.Limit)] = ["Limit must be between 1 and 100."];

        if (query.AfterId is <= 0)
            errors[nameof(query.AfterId)] = ["AfterId must be greater than zero."];

        if (query.FromUtc.HasValue && query.ToUtc.HasValue &&
            query.FromUtc.Value >= query.ToUtc.Value)
        {
            errors[nameof(query.ToUtc)] = ["ToUtc must be later than FromUtc."];
        }

        if (query is GetBackupsQuery backups)
        {
            if (backups.Search?.Trim().Length > 255)
                errors[nameof(backups.Search)] = ["Search must not exceed 255 characters."];

            if (backups.Status.HasValue && !Enum.IsDefined(backups.Status.Value))
                errors[nameof(backups.Status)] = ["Backup status is invalid."];
        }

        if (query is GetRestoresQuery restores)
        {
            if (restores.BackupId is <= 0)
                errors[nameof(restores.BackupId)] = ["BackupId must be greater than zero."];

            if (restores.Status.HasValue && !Enum.IsDefined(restores.Status.Value))
                errors[nameof(restores.Status)] = ["Restore status is invalid."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public void ValidateId(long id)
    {
        if (id <= 0)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["Id"] = ["Id must be greater than zero."]
            });
        }
    }
}
