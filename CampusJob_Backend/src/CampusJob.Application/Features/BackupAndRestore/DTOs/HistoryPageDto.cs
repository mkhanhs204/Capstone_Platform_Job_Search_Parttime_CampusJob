using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.BackupAndRestore.DTOs
{
    public sealed record HistoryPageDto<T>(
        IReadOnlyList<T> Items,
        bool HasMore,
        long? NextAfterId);
}
