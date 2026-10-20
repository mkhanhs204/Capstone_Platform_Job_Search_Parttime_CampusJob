using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Report.Commands.CreationModerationAction
{
    public sealed class CreateModerationActionCommand
    {
        public ModerationActionAction Action { get; set; }
        public string? Reason { get; set; }
        public string? NewStatus { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
