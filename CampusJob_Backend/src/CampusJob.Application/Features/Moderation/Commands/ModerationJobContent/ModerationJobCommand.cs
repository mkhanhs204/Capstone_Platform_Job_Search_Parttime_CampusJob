using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.Commands.ModerationJobContent
{
    public class ModerationJobContentCommand
    {
        public ModerationActionAction? Action { get; set; }
        public string? Reason { get; set; }
        public Guid? ExpectedVersion { get; init; }
    }
}
