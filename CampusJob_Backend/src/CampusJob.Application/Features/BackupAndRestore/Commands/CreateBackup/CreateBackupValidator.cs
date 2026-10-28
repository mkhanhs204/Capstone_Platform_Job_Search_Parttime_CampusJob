using CampusJob.Application.Common.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup
{
    public sealed class CreateBackupValidator
    {
    public void Validate(CreateBackupCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var errors = new Dictionary<string, string[]>();

        var name = command.BackupName?.Trim();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 255)
        {
            errors[nameof(command.BackupName)] =
                ["BackupName must contain between 1 and 255 characters."];
        }

        if (command.Reason?.Trim().Length > 500)
        {
            errors[nameof(command.Reason)] =
                ["Reason must not exceed 500 characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
    }
}
